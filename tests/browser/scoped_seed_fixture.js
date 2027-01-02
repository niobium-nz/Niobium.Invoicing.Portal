async x=>{
              const token=localStorage.getItem('accessToken');
              if(!token) throw new Error('Missing synthetic app token');
              let part=token.split('.')[1].replace(/-/g,'+').replace(/_/g,'/'); const claims=JSON.parse(atob(part.padEnd(Math.ceil(part.length/4)*4,'=')));
              const sid=claims['http://schemas.xmlsoap.org/ws/2005/05/identity/claims/sid'] ?? claims.sid;
              const group=claims['http://schemas.microsoft.com/ws/2008/06/identity/claims/groupsid'] ?? claims.groupsid;
              if(!sid||!group||sid.toLowerCase()!==x.owner || group.toLowerCase()!==x.app) throw new Error('Unexpected synthetic owner/group');
              const hdr={Authorization:'Bearer '+token,'Content-Type':'application/json'};
              const post=(path,body)=>fetch(x.api+path,{method:'POST',headers:hdr,cache:'no-store',redirect:'error',body:JSON.stringify(body)});
              const noStore=r=>(r.headers.get('cache-control')||'').split(',').some(v=>v.trim().toLowerCase()==='no-store');
              const details={name:'Synthetic Portal billee',culture:'en-NZ',currency:'NZD',timeZone:'Pacific/Auckland',country:'NZ'};
              // One create-only attempt. The private receipt already records exact
              // intended IDs; any uncertain outcome stops with no issue or replay.
              const created=await post('/billees/create',{billeeId:x.billee,details});
              if(created.status!==200) return {create:created.status};
              if(!noStore(created)) throw new Error('Unexpected fixture create cache contract');
              const receipt=await created.json();
              if(receipt.billeeId!==x.billee || typeof receipt.version!=='string' || !receipt.version.trim()
                 || receipt.version.trim()!==receipt.version || receipt.version==='*' || receipt.disabledAt!=null)
                  throw new Error('Unexpected fixture create receipt');
              const found=await post('/billees/get',{billeeId:x.billee});
              if(found.status!==200) return {create:created.status,lookup:found.status};
              if(!noStore(found)) throw new Error('Unexpected fixture lookup cache contract');
              const record=await found.json();
              if(record.billeeId!==x.billee || record.version!==receipt.version || record.disabledAt!=null
                 || !record.details || !Object.entries(details).every(([key,value])=>record.details[key]===value))
                  throw new Error('Unexpected exact owned fixture readback');
              const payload={tenant:x.app,billerID:x.owner,billeeID:x.billee,invoiceID:x.invoice,terms:'Synthetic test terms',paymentInstructions:'No payment requested',
                 invoiceItems:[{invoice:x.created,id:2,subject:x.marker+' second',description:'Synthetic second line',unitPriceCurrency:'NZD',unitPriceCents:1234,quantity:2,lineTotalCurrency:'NZD',lineTotalCents:2468},
                               {invoice:x.created,id:1,subject:x.marker+' first',description:'Synthetic first line',unitPriceCurrency:'NZD',unitPriceCents:1000,quantity:1,lineTotalCurrency:'NZD',lineTotalCents:1000}],
                 notifyBillee:false};
              const issued=await post('/invoices',payload);
              return {create:created.status,lookup:found.status,issued:issued.status}
            }