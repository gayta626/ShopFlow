async page => {
 const base='http://127.0.0.1:4174', errors=[];
 page.on('pageerror', e=>errors.push(e.message));
 const product={id:1,name:'Bàn phím thử',sku:'TEST',categoryId:1,layout:'75%',brand:'Demo',price:1000000,stock:5,color:'Black',switchType:'Linear',connectivity:['Wired'],isHotSwappable:true,description:'Bàn phím thử gallery'};
 await page.route('**/api/**', route=> { const path=new URL(route.request().url()).pathname; return route.fulfill({json:path.endsWith('/categories')?[]:path.endsWith('/products/1')?product:{items:[],totalCount:0}}); });
 let images=Array.from({length:5},(_,i)=>({id:i+1,url:'/images/products/'+String(i+1).padStart(32,'0')+'.jpg',altText:'Góc '+(i+1)}));
 let fail=false;
 await page.route('**/api/products/1/images',route=>route.fulfill(fail?{status:503,body:''}:{json:images}));
 await page.route('**/images/products/*.jpg',route=>route.fulfill({path:'web/public/assets/q1-black.jpg',contentType:'image/jpeg'}));
 await page.goto(base+'/products/1');
 await page.getByRole('button',{name:'Xem ảnh Góc 5',exact:true}).click();
 await page.getByRole('button',{name:'Ảnh tiếp theo',exact:true}).click();
 if(await page.getByRole('button',{name:'Xem ảnh Góc 1',exact:true}).getAttribute('aria-pressed')!=='true')throw Error('Wrap');
 await page.locator('.gallery-stage').focus();await page.keyboard.press('ArrowRight');
 await page.getByRole('button',{name:'Phóng to ảnh',exact:true}).click();
 await page.locator('dialog[open]').waitFor();await page.keyboard.press('Escape');
 if(await page.locator('dialog[open]').count())throw Error('Escape');
 for(const width of [1440,1024,768,390,320]){await page.setViewportSize({width,height:900});if(await page.evaluate(()=>document.documentElement.scrollWidth>innerWidth))throw Error('Overflow '+width);}
 await page.setViewportSize({width:390,height:844});await page.screenshot({path:'web/gallery-mobile.png'});
 await page.setViewportSize({width:1440,height:900});await page.screenshot({path:'web/gallery-desktop.png'});
 images=[];await page.reload();await page.getByText('Chưa có ảnh sản phẩm.',{exact:true}).waitFor();
 fail=true;await page.reload();await page.getByText('Chưa tải được ảnh sản phẩm.',{exact:true}).waitFor();
 fail=false;images=[{id:1,url:'/images/products/'+String(1).padStart(32,'0')+'.jpg',altText:''}];
 await page.getByRole('button',{name:'Tải lại ảnh'}).click();await page.locator('.gallery-stage').waitFor();
 if(!await page.getByRole('button',{name:'Ảnh tiếp theo',exact:true}).isDisabled())throw Error('Single');
 await page.route('**/images/products/*.jpg',route=>route.fulfill({status:404,body:''}));await page.reload();await page.locator('.gallery-image-error').waitFor();
 if(errors.length)throw Error(errors.join(';'));
 return {passed:true,checks:['5 images/wrap','keyboard/lightbox/Escape','responsive 320-1440','empty','503/retry','single image','broken image'],errors};
}
