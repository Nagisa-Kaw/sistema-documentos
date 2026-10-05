const h=require('../Produccion/helpers.cjs');
const read=h.sql;
h.transientSqlReadRetries=0;
// Windows occasionally rejects a fresh local socket with 10013. Retry ONLY read-only QA SELECTs.
h.sql=(query,...args)=>{
 for(let attempt=0;attempt<5;attempt++)try{return read(query,...args);}catch(e){
  if(attempt===4||!/^\s*SELECT\b/i.test(query)||!String(e.stderr).includes('(10013)'))throw e;
  h.transientSqlReadRetries++;Atomics.wait(new Int32Array(new SharedArrayBuffer(4)),0,0,250);
 }
};
module.exports=h;
