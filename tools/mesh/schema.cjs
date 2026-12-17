const groups={frill:['frill','frillBack'],cuff:['cuff','back'],upper:['top','topBack'],cape:['cape','lining'],arm:['arm'],fore:['fore'],hand:['hand']}
const fmt='bloom-mesh-2'
function parse(data){
 const legacy=data?.format==='bloom-mesh-1'
 if(!data||(!legacy&&data.format!==fmt)||typeof data.id!=='string'||!/^[a-zA-Z0-9-]{1,80}$/.test(data.id)||!Number.isInteger(data.pose)||data.pose<0||data.pose>100||!data.frames||Array.isArray(data.frames)||typeof data.frames!=='object')throw Error()
 const out={},used=new Set();let n=0
 for(let [k,v] of Object.entries(data.frames)){
  if(!/^(0|[1-9]\d?|100)$/.test(k)||!v||typeof v!=='object'||Array.isArray(v)!==legacy)throw Error()
  const tracks=out[k]={}
  for(let [name,list] of legacy?[['legacy',v]]:Object.entries(v)){
   if(!Array.isArray(list)||(!legacy&&!Object.hasOwn(groups,name))||(n+=list.length)>140000)throw Error()
   if(!legacy)tracks[name]=[]
   for(let row of list){
    if(!Array.isArray(row)||row.length!==8||typeof row[0]!=='string'||row.slice(1).some(x=>!Number.isFinite(x)||Math.abs(x)>4000))throw Error()
    const [g,s,x,y,r,dx,dy,f]=row
    if((!legacy&&g!==name)||!(g==='cape'?s===0:Math.abs(s)===1)||r<16||r>260||![0,1,2].includes(f)||x<0||x>2048||y<0||y>3072)throw Error()
    for(let dest of legacy&&g==='lower'?['frill','cuff']:[g]){
     if(!Object.hasOwn(groups,dest))throw Error()
     used.add(dest)
     ;(tracks[dest]??=[]).push([dest,s,x,y,r,dx,dy,f])
    }
   }
  }
 }
 // A v1 marker fixed all active tracks. Preserve its zero-displacement anchors,
 // then author new keys exclusively on the layer that is being edited.
 if(legacy){
  if(!used.size){used.add('frill');used.add('cuff')}
  for(let v of Object.values(out))for(let g of used)v[g]??=[]
 }
 const active=typeof data.active==='string'&&Object.hasOwn(groups,data.active)?data.active:'frill'
 return {pose:data.pose,id:data.id,frames:out,format:fmt,active,legacy}
}
if(typeof module!=='undefined'&&module.exports)module.exports=parse

module.exports={parse,groups}
