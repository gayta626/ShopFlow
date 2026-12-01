async page => {
  await page.unrouteAll({behavior:'wait'});
  const errors=[]; page.on('pageerror',e=>errors.push(e.message));
  const base='http://127.0.0.1:4175';
  const photo='/images/products/'+'1'.repeat(32)+'.png';
  let mode='ready', quantity=2;
  await page.route('**/api/**',r=>r.fulfill({json:[]}));
  await page.route('**/api/auth/login',r=>r.fulfill({json:{accessToken:'cart-images-test',expiresAt:new Date(Date.now()+600000).toISOString(),user:{id:999,email:'cart@example.invalid',fullName:'Khách kiểm tra',role:'Customer'}}}));
  await page.route('**/api/cart/items**',r=>{
    if(r.request().method()==='PUT')quantity=r.request().postDataJSON().quantity;
    return r.fulfill({json:{items:[{productId:1,sku:'TEST-75',productName:'Bàn phím thử ảnh',quantity,unitPrice:1000000,stock:10,isAvailable:true,lineTotal:quantity*1000000}],totalAmount:quantity*1000000}});
  });
  await page.route('**/api/products/1/images',r=>r.fulfill(mode==='error'?{status:503}:{json:mode==='empty'?[]:[{url:mode==='file-error'?photo.replace('.png','.jpg'):photo,altText:mode==='fallback'?'':'Bàn phím nhìn từ trên'},{url:photo,altText:'Ảnh thứ hai'}]}));
  await page.route('**/images/products/**',r=>r.fulfill(mode==='file-error'?{status:404}:{path:'web/public/assets/q1-black.jpg',contentType:'image/jpeg'}));
  await page.goto(base+'/login?next=%2Fcart');
  await page.getByLabel('Email',{exact:true}).fill('cart@example.invalid');
  await page.getByLabel('Mật khẩu',{exact:true}).fill('Fake-password-123');
  await page.getByRole('button',{name:'Đăng nhập',exact:true}).click();
  await page.waitForFunction(()=>document.querySelector('.cart-photo img')?.naturalWidth>0);
  if(await page.locator('.cart-photo img').getAttribute('alt')!=='Bàn phím nhìn từ trên')throw Error('Alt');
  if(await page.locator('.cart-photo img').getAttribute('src')!==photo)throw Error('First image');
  if(await page.getByText('Ảnh minh họa',{exact:true}).count())throw Error('Old label');
  for(const width of [1440,1024,768,390,320]){
    await page.setViewportSize({width,height:900});
    if(await page.evaluate(()=>document.documentElement.scrollWidth>innerWidth))throw Error('Overflow '+width);
  }
  await page.setViewportSize({width:1440,height:900});await page.screenshot({path:'.playwright-cli/cart-images-desktop.png',fullPage:true});
  await page.setViewportSize({width:390,height:844});await page.screenshot({path:'.playwright-cli/cart-images-mobile.png',fullPage:true});
  for(const scenario of ['empty','error','file-error','fallback','ready']){
    mode=scenario;await page.getByRole('button',{name:'Làm mới giá và tồn kho'}).click();
    if(mode==='empty')await page.locator('.cart-photo').getByText('Chưa có ảnh sản phẩm',{exact:true}).waitFor();
    else if(mode==='error'||mode==='file-error')await page.locator('.cart-photo').getByText('Chưa tải được ảnh',{exact:true}).waitFor();
    else {await page.waitForFunction(()=>document.querySelector('.cart-photo img')?.naturalWidth>0);if(mode==='fallback'&&await page.locator('.cart-photo img').getAttribute('alt')!=='Bàn phím thử ảnh')throw Error('Name fallback');}
  }
  await page.getByLabel('Số lượng Bàn phím thử ảnh',{exact:true}).fill('3');await page.getByRole('button',{name:'Cập nhật',exact:true}).click();
  await page.getByText('Đã cập nhật số lượng.',{exact:true}).waitFor();if(quantity!==3)throw Error('Quantity');
  await page.locator('.cart-photo').click();await page.waitForURL('**/products/1');
  if(errors.length)throw Error(errors.join(';'));
  await page.unrouteAll({behavior:'wait'});
  return {passed:true,mock:['first image','alt/name fallback','empty','503','file404','reload','update quantity','product link'],widths:[1440,1024,768,390,320],errors};
}
