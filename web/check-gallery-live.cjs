async page => {
 await page.unrouteAll({behavior:'wait'});
 await page.goto('http://127.0.0.1:4174/products/1');
 await page.locator('.gallery-stage, .gallery-feedback').waitFor();
 const response=await page.request.get('http://127.0.0.1:4174/api/products/1/images');
 const images=await response.json();
 const files=[];
 for(const image of images){const r=await page.request.get('http://127.0.0.1:4174'+image.url);files.push({status:r.status(),type:r.headers()['content-type']});}
 await page.setViewportSize({width:390,height:844});await page.evaluate(()=>window.scrollTo(0,0));await page.screenshot({path:'web/gallery-mobile.png'});
 await page.setViewportSize({width:1440,height:900});await page.evaluate(()=>window.scrollTo(0,0));await page.screenshot({path:'web/gallery-desktop.png'});
 return {status:response.status(),count:images.length,files};
}
