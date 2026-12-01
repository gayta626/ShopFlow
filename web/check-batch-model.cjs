async page=>{
 await page.unrouteAll({behavior:'wait'});await page.goto('http://127.0.0.1:4174/');
 return page.evaluate(async()=>{
  const images=await(await fetch('/api/products/3/images')).json();const file=await(await fetch(images[0].url)).blob();const worker=new Worker('/background-worker/remove.js',{type:'module'});window.batchReal={completed:0,status:'running'};
  worker.onerror=e=>{window.batchReal.status=e.message;worker.terminate();};
  worker.onmessage=async({data})=>{if(data.status==='error'){window.batchReal.status=data.message;worker.terminate();}if(data.status==='done'){window.batchReal.completed++;window.batchReal.bytes=data.blob.size;if(window.batchReal.completed<2)worker.postMessage(file);else{window.batchReal.status='done';worker.terminate();}}};worker.postMessage(file);return 'started';
 });
}
