{const store=JSON.parse(localStorage.stub||'{}'),subs=[];const col=p=>p.split('/').slice(0,-1).join('/');
const snap=c=>({docs:Object.keys(store).filter(k=>col(k)===c).map(k=>({id:k.split('/').pop(),exists:true,data:()=>Object.freeze(store[k])})),metadata:{fromCache:false}});
const fire=c=>{localStorage.stub=JSON.stringify(store);subs.filter(s=>s[0]===c).forEach(s=>s[1](snap(c)))};
const need=(p,even)=>{if((p.split('/').length%2===0)!==even)throw TypeError(p)};
const db={doc(p){need(p,true);return{set:async v=>{store[p]=v;fire(col(p))},delete:async()=>{delete store[p];fire(col(p))}}},collection(p){need(p,false);return{onSnapshot(f){subs.push([p,f]);setTimeout(()=>f(snap(p)),50)}}}};
const wait=ms=>new Promise(r=>setTimeout(r,ms));
const sample=async(q,o)=>{window.lastPrompt=q;await wait(100);if(q.startsWith('Write'))return{text:'The Missing Mango\nRafi loved mangoes. "Where is it?" he asked. The bowl was empty.\n\nHis sister smiled. She was drinking tea. It was a warm evening.'};
const out='{"i":0,"t":"রাফি আম ভালোবাসত।","r":"rafi am bhalobashto","w":[{"w":"রাফি","r":"rafi","g":"Rafi"},{"w":"আম","r":"am","g":"mango"},{"w":"ভালোবাসত","r":"bhalobashto","g":"loved"}]}\nnot json <img src=x onerror=window.pwn=1>\n{"i":4,"t":"সে চা খাচ্ছিল।","r":"she cha khachchhilo","w":[{"w":"সে","r":"she","g":"<b>she</b>"},{"w":"চা","r":"cha","g":"tea"},{"w":"খাচ্ছিল","r":"khachchhilo","g":"was drinking"}]}';
let t='';for(const d of out.match(/[^]{1,90}/g)){await wait(20);t+=d;o.onText({text:t,delta:d})}return{text:t}};
sample.json=async q=>{window.lastPrompt=q;await wait(100);return[{w:"শ্বশুর",r:"shoshur",e:"father-in-law",x:"উনি আমার শ্বশুর।",xe:"He is my father-in-law."},{w:"মা",r:"ma",e:"dup"}]};
window.claude={use:async n=>({db,sample,user:{id:async()=>'u1'}})[n]||null};}
