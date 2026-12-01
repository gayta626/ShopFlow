async page=>{
 await page.unrouteAll({behavior:'wait'});const errors=[];page.on('pageerror',e=>errors.push(e.message));
 const base='http://127.0.0.1:4174';
 const products=Array.from({length:4},(_,i)=>({id:i+1,name:'Bàn phím '+(i+1),sku:'TEST-'+i,layout:'75%',switchType:'Linear',connectivity:['Wired'],price:1000000,stock:5,isHotSwappable:true,categoryId:1}));
 const photo='/images/products/'+String(1).padStart(32,'0')+'.jpg';
 await page.route('**/api/categories',r=>r.fulfill({json:[{id:1,name:'75%'}]}));
 await page.route('**/api/products?*',r=>r.fulfill({json:{items:products,totalCount:4,page:1,size:10}}));
 await page.route('**/api/products/*/images',r=>{const id=Number(new URL(r.request().url()).pathname.split('/')[3]);return r.fulfill(id===3?{status:503}:{json:id===2?[]:[{id:1,url:id===4?photo.replace('.jpg','.png'):photo,altText:'Ảnh thật đầu tiên'},{id:2,url:photo,altText:'Ảnh thứ hai'}]});});
 await page.route('**/images/products/*.jpg',r=>r.fulfill({path:'web/public/assets/q1-black.jpg',contentType:'image/jpeg'}));
 await page.route('**/images/products/*.png',r=>r.fulfill({status:404}));
 for(const path of ['/catalog','/']){
  await page.goto(base+path);
  await page.locator('main .product-card').first().waitFor();
  await page.locator('main .product-thumbnail img').first().scrollIntoViewIfNeeded();
  await page.waitForFunction(()=>document.querySelector('main .product-thumbnail img')?.naturalWidth>0);
  if(await page.locator('main .product-thumbnail img').first().getAttribute('alt')!=='Ảnh thật đầu tiên')throw Error('Wrong image');
  await page.locator('main').getByText('Chưa có ảnh sản phẩm',{exact:true}).first().waitFor();
  await page.locator('main').getByText('Chưa tải được ảnh',{exact:true}).first().waitFor();
  if(await page.locator('.product-visual').getByText('Ảnh minh họa',{exact:true}).count())throw Error('Old badge');
  for(const width of [1440,768,390,320]){await page.setViewportSize({width,height:900});if(await page.evaluate(()=>document.documentElement.scrollWidth>innerWidth))throw Error('Overflow '+path+width);}
 }
 await page.goto(base+'/catalog');await page.locator('main .product-card').first().waitFor();
 await page.setViewportSize({width:1440,height:900});await page.locator('.catalog-grid').scrollIntoViewIfNeeded();await page.screenshot({path:'web/thumbnails-desktop.png'});
 await page.setViewportSize({width:390,height:844});await page.locator('main .product-card').first().scrollIntoViewIfNeeded();await page.screenshot({path:'web/thumbnails-mobile.png'});
 await page.locator('main .product-card a').first().click();await page.waitForURL('**/products/1');
 if(errors.length)throw Error(errors.join(';'));
 await page.unrouteAll({behavior:'wait'});
 return {passed:true,checks:['home/catalog first image','alt text','empty','503','404 file','responsive 320-1440','product link'],errors};
}
