async page => {
  await page.unrouteAll({behavior:'wait'});
  const errors=[];page.on('pageerror',e=>errors.push(e.message));let count=0;
  await page.route('**/api/**',r=>r.fulfill({json:[]}));
  await page.route('**/api/products?**',r=>r.fulfill({json:{items:[],totalCount:0,page:1,size:12}}));
  await page.route('**/api/cart/items',r=>r.fulfill({json:{items:[],totalAmount:0}}));
  await page.route('**/api/auth/login',r=>r.fulfill({json:{accessToken:'widget-test',expiresAt:new Date(Date.now()+600000).toISOString(),user:{id:999,email:'widget@example.invalid',fullName:'Khách thử',role:'Customer'}}}));
  await page.route('**/api/chat',r=>{count++;return r.fulfill({json:{answer:'Bạn muốn tìm bàn phím trong khoảng giá nào?',products:[],sources:[],dataAsOf:new Date().toISOString(),traceId:'widget-test'}});});
  await page.goto('http://127.0.0.1:4177/login?next=%2Fcart');
  await page.getByLabel('Email',{exact:true}).fill('widget@example.invalid');await page.getByLabel('Mật khẩu',{exact:true}).fill('Fake-password-123');await page.getByRole('button',{name:'Đăng nhập',exact:true}).click();await page.waitForURL('**/cart');
  await page.getByRole('button',{name:'Tư vấn bàn phím ↗',exact:true}).click();
  await page.getByRole('dialog',{name:'Tư vấn bàn phím'}).waitFor();
  if(!page.url().endsWith('/cart'))throw Error('Unexpected navigation');
  await page.getByLabel('Câu hỏi của bạn').fill('Tìm bàn phím');await page.getByRole('button',{name:'Gửi câu hỏi ↗'}).click();await page.locator('.chat-assistant').waitFor();
  await page.getByRole('button',{name:'Đóng hộp chat'}).click();
  if(await page.getByRole('dialog',{name:'Tư vấn bàn phím'}).isVisible())throw Error('Not closed');
  await page.getByRole('link',{name:'Tiếp tục mua sắm',exact:true}).click();await page.waitForURL('**/catalog');
  await page.getByRole('button',{name:'Tư vấn bàn phím ↗',exact:true}).click();
  await page.locator('.chat-assistant').waitFor();if(count!==1)throw Error('Request repeated');
  if(await page.locator('main').count()!==1)throw Error('Duplicate main');
  for(const width of [1440,1024,768,390,320]){
    await page.setViewportSize({width,height:844});
    const box=await page.locator('.chat-widget-panel').boundingBox();
    if(!box||box.x<0||box.y<0||box.x+box.width>width||box.y+box.height>844)throw Error('Panel bounds '+width);
    if(await page.locator('.chat-widget-panel').evaluate(el=>el.scrollWidth>el.clientWidth))throw Error('Panel overflow '+width);
  }
  await page.setViewportSize({width:1440,height:900});await page.screenshot({path:'.playwright-cli/chat-widget-desktop.png'});
  await page.setViewportSize({width:390,height:844});await page.screenshot({path:'.playwright-cli/chat-widget-mobile.png'});
  await page.getByLabel('Câu hỏi của bạn').focus();await page.keyboard.press('Escape');
  if(await page.locator('.chat-widget-panel').isVisible())throw Error('Escape');
  if(!await page.locator('.chat-launcher').evaluate(el=>el===document.activeElement))throw Error('Focus not returned');
  if(errors.length)throw Error(errors.join(';'));
  return {passed:true,historyPreserved:true,noNavigation:true,widths:[1440,1024,768,390,320],errors};
}
