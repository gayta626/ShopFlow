async page=>{
 await page.unrouteAll({behavior:'wait'});
 const base='http://127.0.0.1:4174';
 const response=await page.request.get(base+'/api/products/3/images');const images=await response.json();
 await page.goto(base+'/catalog');
 const card=page.locator('main .product-card').filter({has:page.locator('a[href="/products/3"]')});
 await card.waitFor();await card.scrollIntoViewIfNeeded();
 if(images.length){await card.locator('img').waitFor();await page.waitForFunction(()=>document.querySelector('main a[href="/products/3"] .product-thumbnail img')?.naturalWidth>0);if(await card.locator('img').getAttribute('src')!==images[0].url)throw Error('Not first image');}
 return {status:response.status(),imageCount:images.length,realImageLoaded:images.length>0};
}
