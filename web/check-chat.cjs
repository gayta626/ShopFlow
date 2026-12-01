async page => {
  await page.unrouteAll({behavior:'wait'});
  await page.addInitScript(() => { window.confirm = () => true; });
  const errors=[];page.on('pageerror',e=>errors.push(e.message));
  const base='http://127.0.0.1:4177';let mode='ready',role='Customer',requests=[];
  const product={id:7,sku:'TEST-7',name:'Bàn phím Bluetooth 75%',layout:'75%',brand:'Demo',switchType:'Linear',connectivity:['Bluetooth'],color:'Black',isHotSwappable:true,price:1500000,stock:3,url:'/products/7'};
  await page.route('**/api/**',r=>r.fulfill({json:[]}));
  await page.route('**/api/products/7/images',r=>r.fulfill({json:[{url:'/images/products/'+'1'.repeat(32)+'.jpg',altText:'Bàn phím thử giao diện'}]}));
  await page.route('**/images/products/**',r=>r.fulfill({path:'web/public/assets/q1-black.jpg',contentType:'image/jpeg'}));
  await page.route('**/api/auth/login',r=>r.fulfill({json:{accessToken:'chat-test-'+role,expiresAt:new Date(Date.now()+600000).toISOString(),user:{id:999,email:'chat@example.invalid',fullName:'Khách kiểm tra',role}}}));
  await page.route('**/api/chat',async r=>{
    requests.push(r.request().postDataJSON());
    if(mode==='429')return r.fulfill({status:429,headers:{'Retry-After':'2'},json:{retryAfterSeconds:2}});
    if(mode==='503'||mode==='504'||mode==='401')return r.fulfill({status:Number(mode),json:{}});
    if(mode==='network')return r.abort();
    if(mode==='slow')await new Promise(resolve=>setTimeout(resolve,400));
    return r.fulfill({json:{answer:mode==='empty'?'Chưa tìm thấy sản phẩm.':'Bạn có thể tham khảo các bàn phím dưới đây. <script>alert(1)</script>',products:mode==='empty'?[]:[product],sources:mode==='empty'?[]:[{kind:'product',id:'7',version:'42',url:'javascript:alert(1)'},{kind:'policy',id:'shipping',version:'v1',url:'https://evil.example'}],dataAsOf:'2026-11-30T10:00:00Z',traceId:'trace-test',searchContext:{minPrice:1000000,maxPrice:2000000,connectivity:2}}});
  });
  await page.goto(base+'/chat');await page.getByRole('heading',{name:'Đăng nhập để bắt đầu'}).waitFor();
  await page.getByRole('link',{name:'Đăng nhập',exact:true}).click();
  async function login(){await page.getByLabel('Email',{exact:true}).fill('chat@example.invalid');await page.getByLabel('Mật khẩu',{exact:true}).fill('Fake-password-123');await page.getByRole('button',{name:'Đăng nhập',exact:true}).click();await page.waitForURL('**/chat');}
  await login();
  async function send(text){await page.getByLabel('Câu hỏi của bạn').fill(text);await page.getByRole('button',{name:'Gửi câu hỏi ↗',exact:true}).click();}
  await send('Tìm bàn phím');await page.locator('.chat-assistant').first().waitFor();
  if(requests[0].history.length)throw Error('Initial history');
  await page.waitForFunction(()=>document.querySelector('.chat-source-product img')?.naturalWidth>0);
  if(!await page.locator('.chat-source-product').first().innerText().then(text=>text.includes(product.name)))throw Error('Source product name');
  if(await page.getByText('Sản phẩm #7',{exact:true}).count())throw Error('Old numeric source label');
  if(await page.locator('.chat-sources a').first().getAttribute('href')!=='/products/7')throw Error('Product source unsafe');
  if(await page.locator('.chat-sources a').nth(1).getAttribute('href')!=='/api/store-policies/shipping')throw Error('Policy source unsafe');
  if(await page.locator('.chat-assistant script').count())throw Error('HTML injection');
  await send('Mẫu nào có Bluetooth?');await page.waitForFunction(()=>document.querySelectorAll('.chat-assistant').length===2);
  if(requests[1].searchContext?.connectivity!==2||requests[1].searchContext?.minPrice!==1000000)throw Error('Lost search filters');
  if(requests[1].history.length!==2||!requests[1].history[1].content.includes('ID 7'))throw Error('History context');
  for(let i=0;i<3;i++){await send('Câu hỏi '+i);await page.waitForFunction(n=>document.querySelectorAll('.chat-assistant').length===n,i+3);}
  if(requests.at(-1).history.length!==6||requests.at(-1).history.some(m=>m.content.length>2000))throw Error('History limit');
  for(const width of [1440,1024,768,390,320]){await page.setViewportSize({width,height:900});if(await page.evaluate(()=>document.documentElement.scrollWidth>innerWidth))throw Error('Overflow '+width);}
  await page.setViewportSize({width:1440,height:1000});await page.screenshot({path:'.playwright-cli/chat-desktop.png',fullPage:true});
  await page.setViewportSize({width:390,height:844});await page.screenshot({path:'.playwright-cli/chat-mobile.png',fullPage:true});
  await page.getByRole('button',{name:'Xóa hội thoại'}).click();await page.getByRole('heading',{name:'Bạn đang tìm gì?'}).waitFor();
  mode='429';await send('Giới hạn');await page.getByRole('alert').waitFor();if(requests.at(-1).searchContext!==null)throw Error('Filters not cleared');if(!await page.getByRole('button',{name:'Gửi câu hỏi ↗'}).isDisabled())throw Error('No cooldown');
  await page.waitForFunction(()=>!document.querySelector('.chat-compose-actions button').disabled);
  const count=requests.length;await page.waitForTimeout(300);if(requests.length!==count)throw Error('Auto retry');
  for(const scenario of ['503','504','network']){mode=scenario;await send('Thử lỗi');await page.getByRole('alert').waitFor();if(await page.getByLabel('Câu hỏi của bạn').inputValue()!=='Thử lỗi')throw Error('Lost draft');}
  mode='empty';await send('Không tìm thấy');await page.locator('.chat-assistant').waitFor();if(await page.locator('.chat-products .product-card').count())throw Error('Empty cards');
  mode='401';await send('Hết phiên');await page.getByRole('heading',{name:'Đăng nhập để bắt đầu'}).waitFor();
  role='Admin';await page.getByRole('link',{name:'Đăng nhập',exact:true}).click();await login();await page.getByRole('heading',{name:'Dành cho khách hàng'}).waitFor();
  if(await page.locator('textarea').count())throw Error('Admin input');
  if(errors.length)throw Error(errors.join(';'));
  await page.evaluate(() => { window.__chatTestPassed = true; });
  return {passed:true,requests:requests.length,widths:[1440,1024,768,390,320],errors};
}
