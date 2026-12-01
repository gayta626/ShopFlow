async page => {
 const base='http://127.0.0.1:4174',errors=[];page.on('pageerror',e=>errors.push(e.message));await page.unrouteAll({behavior:'wait'});
 await page.addInitScript(() => { window.Worker = class { postMessage(file) { this.timer=setTimeout(async()=>{const canvas=document.createElement('canvas');canvas.width=20;canvas.height=20;const context=canvas.getContext('2d');context.fillStyle='red';context.fillRect(5,5,10,10);canvas.toBlob(blob=>this.onmessage?.({data:{status:'done',blob}}),'image/png');},100); } terminate(){clearTimeout(this.timer);} }; });
 let mode='',writes=0,role='Admin',reads=0;
 const product={id:7,sku:'UI-TEST',name:'Bàn phím thử nghiệm',brand:'ShopFlow',categoryId:1,layout:'75%',color:'Đen',switchType:'Linear',connectivity:['Wired'],isHotSwappable:null,description:'',price:1500000,stock:10,isActive:false,rowVersion:42};
 let images=[{id:1,url:'/images/products/'+String(1).padStart(32,'0')+'.jpg',altText:'Mặt trước',sortOrder:0}];
 await page.route('**/api/auth/login',r=>r.fulfill({json:{accessToken:'image-test-only',expiresAt:new Date(Date.now()+600000).toISOString(),user:{id:1,role,email:'ui@example.invalid',fullName:'Admin'}}}));
 await page.route('**/api/categories',r=>r.fulfill({json:[{id:1,name:'75%'}]}));
 await page.route('**/api/admin/products/7',r=>r.fulfill({json:product}));
 await page.route('**/images/products/*.jpg',r=>r.fulfill({path:'web/public/assets/q1-black.jpg',contentType:'image/jpeg'}));
 await page.route('**/api/admin/products/7/images**',r=>{
  if(r.request().headers().authorization!=='Bearer image-test-only')throw Error('Bearer');
  const method=r.request().method();
  if(method==='GET'){reads++;return r.fulfill(mode==='401'?{status:401}:{json:images});}
  writes++;if(mode==='network')return r.abort('failed');if(mode==='400')return r.fulfill({status:400,json:{message:'Ảnh không hợp lệ.'}});
  if(method==='POST'){
   if(!r.request().headers()['content-type'].startsWith('multipart/form-data; boundary='))throw Error('Multipart');
   const body=r.request().postData();if(writes===1&&!body.includes('no-background.png'))throw Error('Missing processed PNG');if(!body.includes('name="file"')||!body.includes('name="altText"')||!body.includes('name="sortOrder"'))throw Error('Fields');
   const item={id:2,url:'/images/products/'+String(2).padStart(32,'0')+'.jpg',altText:'Mặt sau',sortOrder:1};images.push(item);return r.fulfill({status:201,json:item});
  }
  images=images.filter(i=>i.id!==Number(new URL(r.request().url()).pathname.split('/').pop()));return r.fulfill({status:204});
 });
 async function enter(){await page.goto(base+'/admin/products/7');await page.getByRole('link',{name:'Đăng nhập',exact:true}).click();await page.getByLabel('Email',{exact:true}).fill('ui@example.invalid');await page.getByLabel('Mật khẩu',{exact:true}).fill('test-only');await page.getByRole('button',{name:'Đăng nhập',exact:true}).click();}
 await enter();await page.getByRole('button',{name:'Xóa ảnh 1',exact:true}).waitFor();
 if(await page.getByLabel('Thứ tự ảnh',{exact:true}).inputValue()!=='1')throw Error('Initial next order');
 await page.getByLabel('Chọn ảnh',{exact:true}).setInputFiles('web/public/assets/q1-black.jpg');await page.getByRole('button',{name:'Xóa nền',exact:true}).click();await page.getByRole('button',{name:'Dùng ảnh đã xóa nền',exact:true}).click();await page.getByText('Sẽ upload: ảnh PNG đã xóa nền.',{exact:true}).waitFor();await page.screenshot({path:'web/background-preview.png',fullPage:true});await page.getByLabel('Mô tả ảnh',{exact:true}).fill(' Mặt sau ');await page.getByLabel('Thứ tự ảnh',{exact:true}).fill('1');await page.getByRole('button',{name:'Tải ảnh lên',exact:true}).click();await page.getByRole('button',{name:'Xóa ảnh 2',exact:true}).waitFor();
 if(await page.getByLabel('Thứ tự ảnh',{exact:true}).inputValue()!=='2')throw Error('Next order after upload');
 await page.getByRole('button',{name:'Xóa ảnh 2',exact:true}).click();await page.getByRole('button',{name:'Giữ ảnh',exact:true}).click();if(writes!==1)throw Error('Cancel wrote');
 await page.getByRole('button',{name:'Xóa ảnh 2',exact:true}).click();await page.getByRole('button',{name:'Xác nhận xóa ảnh',exact:true}).click();await page.getByText('Đã xóa ảnh.',{exact:true}).waitFor();
 mode='400';await page.getByLabel('Chọn ảnh',{exact:true}).setInputFiles('web/public/assets/q1-black.jpg');await page.getByRole('button',{name:'Tải ảnh lên',exact:true}).click();await page.getByText('Ảnh không hợp lệ.',{exact:true}).waitFor();if(await page.getByRole('button',{name:'Tải ảnh lên',exact:true}).isDisabled())throw Error('400 blocked');
 mode='network';await page.getByRole('button',{name:'Tải ảnh lên',exact:true}).click();await page.getByRole('alert').filter({hasText:'Kết quả có thể chưa rõ'}).waitFor();if(!await page.getByRole('button',{name:'Tải ảnh lên',exact:true}).isDisabled())throw Error('Network enabled');
 mode='';await page.getByRole('button',{name:'Tải lại ảnh',exact:true}).click();await page.getByRole('button',{name:'Xóa ảnh 1',exact:true}).waitFor();
 for(const width of [1440,768,390,320]){await page.setViewportSize({width,height:900});if(await page.evaluate(()=>document.documentElement.scrollWidth>innerWidth))throw Error('Overflow '+width);}
 await page.setViewportSize({width:1440,height:1000});await page.locator('.admin-images').scrollIntoViewIfNeeded();await page.screenshot({path:'web/admin-images-desktop.png'});
 await page.setViewportSize({width:390,height:844});await page.locator('.admin-images').scrollIntoViewIfNeeded();await page.screenshot({path:'web/admin-images-mobile.png'});
 mode='401';await page.getByRole('button',{name:'Tải lại ảnh',exact:true}).click();await page.getByRole('heading',{name:'Đăng nhập để quản lý sản phẩm'}).waitFor();
 role='Customer';mode='';const before=reads;await enter();await page.getByRole('heading',{name:'Khu vực dành cho quản trị viên'}).waitFor();if(reads!==before)throw Error('Customer read');
 if(errors.length)throw Error(errors.join(';'));
 return {passed:true,checks:['inactive list','multipart upload','delete/cancel','400','network block/reload','401','Customer gate','responsive 320-1440'],writesMocked:writes};
}
