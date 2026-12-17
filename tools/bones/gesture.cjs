'use strict'
const {rig,clamp}=require('./fold.cjs')
const deg=180/Math.PI
const angle=([x,y],[a,b])=>Math.atan2(b-y,a-x)*deg
const angles=({S,E,W})=>[angle(S,E),angle(E,W)-angle(S,E)]
const reference=[1,-1].map(side=>angles(rig(side,0)))
function local(r,i){
 const [a,b]=angles(r)
 return [a-reference[i][0],b-reference[i][1]]
}
// Only the authored arm example uses anatomical limits measured from hanging.
// Manual keyframes have the remaining local angle, not a second full range.
function available(l,r,i){
 const [a,b]=local(r,i)
 return {...l,min1:l.min1-a,max1:l.max1-a,min2:l.min2-b,max2:l.max2-b}
}
function progress(chain,p,i){
 const track=chain.fold
 if(!track)return p/100
 let a=0,b=100
 for(const k of Object.keys(track).map(Number)){
   if(k<=p)a=k
   if(k>=p){b=k;break}
 }
 const t=a===b?0:(p-a)/(b-a)
 const desired=clamp((track[a]+t*(track[b]-track[a]))/100)
 const l=chain.limits
 if(!l?.enabled)return desired
 // Both joint angles are monotone along the calibrated path. Shorten reach
 // before solving cloth so palm turn, contact, and both linings stay in sync.
 const good=f=>{
   const [u,v]=local(rig(i?-1:1,f),i)
   return u>=l.min1&&u<=l.max1&&v>=l.min2&&v<=l.max2
 }
 if(good(desired))return desired
 let lo=0,hi=desired
 for(let n=0;n<18;n++){const mid=(lo+hi)/2;if(good(mid))lo=mid;else hi=mid}
 return lo
}
const sweep=[1,-1].map(s=>[0,1].map(p=>{const r=rig(s,p);return [r.S[0],r.E[0],r.W[0]]}))
module.exports={progress,available,sweep}
