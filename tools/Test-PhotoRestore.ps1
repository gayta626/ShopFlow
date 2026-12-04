#Requires -Version 7.4
# Run from the ShopFlow repository root.
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$tag = [guid]::NewGuid().ToString('N').Substring(0, 12)
$network = "shopflow-restore-$tag"
$db = "$network-db"
$apps = @()
$root = New-Item -ItemType Directory -Path "../ShopFlow-Backups/photo-check-$tag"
$main = New-Item -ItemType Directory -Path "$root/main"
$demo = New-Item -ItemType Directory -Path "$root/demo"
$remote = "/tmp/$tag.dump"

docker compose up -d --wait api
try {
    docker compose stop api
    docker compose exec -T db sh -c 'pg_dump -U "$POSTGRES_USER" -d "$POSTGRES_DB" -Fc -f "$1"' sh $remote
    docker compose cp "db:$remote" "$main/shopflow.dump"
    docker compose cp 'api:/app/App_Data/product-images' "$main/product-images"
} finally {
    docker compose start api
    docker compose exec -T db rm -f $remote
}

docker network create $network | Out-Null
try {
    $pw = [guid]::NewGuid().ToString('N')
    docker run -d --rm --network $network --name $db -e "POSTGRES_PASSWORD=$pw" postgres:17 | Out-Null
    for ($i = 0; $i -lt 45; $i++) {
        try { docker exec $db pg_isready -h 127.0.0.1 -U postgres | Out-Null; break }
        catch { if ($i -eq 44) { throw }; Start-Sleep 1 }
    }

    foreach ($stage in 'source', 'restored') {
        $folder = if ($stage -eq 'source') { $main } else { $demo }
        docker exec $db createdb -U postgres $stage
        docker cp "$folder/shopflow.dump" "${db}:/tmp/$stage.dump"
        docker exec $db pg_restore --exit-on-error --single-transaction --no-owner --no-acl -U postgres -d $stage "/tmp/$stage.dump"
        $api = "$network-$stage"
        $key = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
        docker create --network $network --name $api -p '127.0.0.1::8080' -e "ConnectionStrings__DefaultConnection=Host=$db;Database=$stage;Username=postgres;Password=$pw" -e "Jwt__Key=$key" shopflow-api:dev | Out-Null
        $apps += $api
        docker cp "$folder/product-images/." "${api}:/app/App_Data/product-images/"
        docker start $api | Out-Null
        $base = 'http://' + (docker port $api 8080/tcp)
        for ($i = 0; $i -lt 30; $i++) {
            try { $catalog = Invoke-RestMethod "$base/api/products?page=1&size=1"; break }
            catch { if ($i -eq 29) { throw }; Start-Sleep 1 }
        }
        if ($stage -eq 'source') {
            $id = $catalog.items[0].id
            $email = "photo-$tag@example.org"
            $login = @{email=$email; password=[guid]::NewGuid().ToString('N')}
            Invoke-RestMethod "$base/api/auth/register" -Method Post -ContentType application/json -Body (($login + @{fullName='Photo Restore Demo'}) | ConvertTo-Json) | Out-Null
            ('UPDATE "Users" SET "Role"=''Admin'' WHERE "Email"=''' + $email + ''';') | docker exec -i $db psql -X -v ON_ERROR_STOP=1 -U postgres -d source
            $auth = Invoke-RestMethod "$base/api/auth/login" -Method Post -ContentType application/json -Body ($login | ConvertTo-Json)
            $upload = Invoke-WebRequest "$base/api/admin/products/$id/images" -Method Post -Headers @{Authorization="Bearer $($auth.accessToken)"} -Form @{file=(Get-Item web/public/assets/keyboard.jpg); altText='Backup demo'}
            if ($upload.StatusCode -ne 201) { throw 'Upload failed.' }
            $url = ($upload.Content | ConvertFrom-Json).url
        }
        $list = Invoke-RestMethod "$base/api/products/$id/images"
        if ($url -notin $list.url) { throw 'Image missing from public catalog.' }
        $bytes = (Invoke-WebRequest "$base$url").Content
        $hash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([byte[]]$bytes))
        if ($stage -eq 'source') {
            $original = $hash
            docker stop $api | Out-Null
            docker exec $db pg_dump -U postgres -d source -Fc -f /tmp/demo.dump
            docker cp "${db}:/tmp/demo.dump" "$demo/shopflow.dump"
            docker cp "${api}:/app/App_Data/product-images" "$demo/product-images"
        } else {
            if ($hash -ne $original) { throw 'Restored image differs.' }
            'SELECT (SELECT count(*) FROM "__EFMigrationsHistory") migrations, (SELECT count(*) FROM "ProductImages") images;' | docker exec -i $db psql -X -v ON_ERROR_STOP=1 -U postgres -d restored
            Write-Output "Product=$id URL=$url SHA256=$hash bytes=$($bytes.Length) backups=$root"
        }
    }
} finally {
    foreach ($app in $apps) { docker rm -f $app | Out-Null }
    docker rm -fv $db | Out-Null
    docker network rm $network | Out-Null
}
