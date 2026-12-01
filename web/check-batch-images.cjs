async page => {
 await page.unrouteAll({behavior:'wait'});
 const errors=[];page.on('pageerror',e=>errors.push(e.message));
 await page.addInitScript(()=>{window.Worker=class{postMessage(file){this.timer=setTimeout(()=>{if(file.name.includes('bad'))this.onmessage({data:{status:'error',message:'Không nhận diện được sản phẩm.'}});else this.onmessage({data:{status:'done',blob:file}});},100);}terminate(){clearTimeout(this.timer);}};});
 const base='http://127.0.0.1:4174';let writes=[],images=[],rejectOrder=null,unknown=false;
 const product={id:7,sku:'UI-TEST',name:'Bàn phím thử',brand:'Demo',categoryId:1,layout:'75%',color:'Black',switchType:'Linear',connectivity:['Wired'],isHotSwappable:true,description:'',price:1000000,stock:10,isActive:false,rowVersion:42};
 await page.route('**/api/auth/login',r=>r.fulfill({json:{accessToken:'batch-test',expiresAt:new Date(Date.now()+600000).toISOString(),user:{id:1,role:'Admin',email:'ui@example.invalid',fullName:'Admin'}}}));
 await page.route('**/api/categories',r=>r.fulfill({json:[{id:1,name:'75%'}]}));
 await page.route('**/api/admin/products/7',r=>r.fulfill({json:product}));
 await page.route('**/api/admin/products/7/images',r=>{
  if(r.request().headers().authorization!=='Bearer batch-test')throw Error('Bearer');
  if(r.request().method()==='GET')return r.fulfill({json:images});
  const body=r.request().postData(),order=body.match(/name="sortOrder"\r\n\r\n(\d+)/)?.[1];writes.push({order,body});
  if(unknown)return r.abort('failed');
  if(order===rejectOrder)return r.fulfill({status:400,json:{message:'Ảnh không hợp lệ.'}});
  const image={id:images.length+1,url:'/assets/q1-black.jpg',sortOrder:Number(order),altText:'Ảnh'};images.push(image);return r.fulfill({status:201,json:image});
 });
 await page.goto(base+'/admin/products/7');await page.getByRole('link',{name:'Đăng nhập',exact:true}).click();await page.getByLabel('Email',{exact:true}).fill('ui@example.invalid');await page.getByLabel('Mật khẩu',{exact:true}).fill('test-only');await page.getByRole('button',{name:'Đăng nhập',exact:true}).click();await page.getByLabel('Chọn ảnh',{exact:true}).waitFor();
 const photo=await(await page.request.get(base+'/assets/q1-black.jpg')).body();const files=['one.jpg','two.jpg','bad.jpg'].map(name=>({name,mimeType:'image/jpeg',buffer:photo}));
 await page.getByLabel('Chọn ảnh',{exact:true}).setInputFiles(files);
 for(let i=1;i<=3;i++)if(await page.getByLabel('Thứ tự ảnh '+i,{exact:true}).inputValue()!==String(i-1))throw Error('Order');
 await page.getByRole('button',{name:'Xóa nền tất cả',exact:true}).click();await page.getByText('Đã xử lý lượt ảnh.',{exact:false}).waitFor();
 await page.getByRole('button',{name:'Tải tất cả lên (2)',exact:true}).waitFor();
 rejectOrder='1';await page.getByRole('button',{name:'Tải tất cả lên (2)',exact:true}).click();await page.getByText('Ảnh không hợp lệ.',{exact:true}).waitFor();
 if(writes.length!==2||!writes[0].body.includes('one-no-background.png'))throw Error('Batch PNG');
 rejectOrder=null;await page.getByRole('button',{name:'Tải tất cả lên (1)',exact:true}).click();await page.getByRole('button',{name:'Tải tất cả lên (0)',exact:true}).waitFor();if(writes.length!==3||writes[2].order!=='1')throw Error('Duplicate upload');
 await page.locator('.batch-image-grid>li').nth(2).getByRole('button',{name:'Giữ ảnh gốc',exact:true}).click();
 unknown=true;await page.getByRole('button',{name:'Tải tất cả lên (1)',exact:true}).click();await page.getByText('Chưa rõ kết quả.',{exact:false}).waitFor();if(!await page.getByRole('button',{name:'Tải tất cả lên (0)',exact:true}).isDisabled())throw Error('Unknown retry');
 for(const width of [1440,768,390,320]){await page.setViewportSize({width,height:900});if(await page.evaluate(()=>document.documentElement.scrollWidth>innerWidth))throw Error('Overflow '+width);}
 await page.setViewportSize({width:1440,height:900});await page.locator('.batch-upload').scrollIntoViewIfNeeded();await page.screenshot({path:'web/batch-desktop.png'});
 await page.setViewportSize({width:390,height:844});await page.locator('.batch-upload').scrollIntoViewIfNeeded();await page.screenshot({path:'web/batch-mobile.png'});
 // Start a new selection, then stop before the worker finishes. No HTTP write is allowed.
 await page.getByRole('button',{name:'Dọn ảnh đã tải',exact:true}).click();await page.locator('.batch-image-grid>li').getByRole('button',{name:'Bỏ khỏi lượt chọn'}).click();
 await page.getByLabel('Chọn ảnh',{exact:true}).setInputFiles(files.slice(0,2));const before=writes.length;
 await page.getByRole('button',{name:'Xóa nền tất cả',exact:true}).click();await page.getByRole('button',{name:'Dừng xử lý',exact:true}).click();await page.getByRole('button',{name:'Xóa nền tất cả',exact:true}).waitFor();if(writes.length!==before)throw Error('Cancel wrote');
 if(errors.length)throw Error(errors.join(';'));
 return {passed:true,writesMocked:writes.length,checks:['multi-select','orders','batch removal/PNG','failed removal excluded','partial400/retry only failed','network unknown excluded','cancel','responsive']};
}
