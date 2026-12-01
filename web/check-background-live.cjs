async page=>{
 await page.unrouteAll({behavior:'wait'});await page.goto('http://127.0.0.1:4174/');
 return await page.evaluate(async()=>{
  const images=await (await fetch('/api/products/3/images')).json();const file=await (await fetch(images[0].url)).blob();window.bgCheck={status:'starting'};
  const worker=new Worker('/background-worker/remove.js',{type:'module'});window.bgWorker=worker;
  worker.onerror=e=>{window.bgCheck={status:'error',message:e.message};};
  worker.onmessage=async({data})=>{window.bgCheck={status:data.status,message:data.message};if(data.blob){const bitmap=await createImageBitmap(data.blob);const canvas=document.createElement('canvas');canvas.width=bitmap.width;canvas.height=bitmap.height;const ctx=canvas.getContext('2d');ctx.drawImage(bitmap,0,0);const pixels=ctx.getImageData(0,0,canvas.width,canvas.height).data;let transparent=0,opaque=0;for(let i=3;i<pixels.length;i+=4){if(pixels[i]<10)transparent++;if(pixels[i]>245)opaque++;}window.bgCheck={status:'done',bytes:data.blob.size,transparent,opaque,width:bitmap.width,height:bitmap.height};const img=document.createElement('img');img.src=URL.createObjectURL(data.blob);img.style='max-width:90vw;max-height:90vh;background:#bfcbd0';document.body.replaceChildren(img);worker.terminate();}};
  worker.postMessage(file);return 'started';
 });
}
