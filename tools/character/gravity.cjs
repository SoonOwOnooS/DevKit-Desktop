'use strict'
// A damped pendulum in canvas coordinates, measured from the downward axis.
// A small static bias preserves the direction in which the lock was drawn.
const TAU=Math.PI*2
const wrap=t=>Math.atan2(Math.sin(t),Math.cos(t))
const bound=(x,a)=>Math.max(-a,Math.min(a,x))
function turn(session,id,o,live,m,locate){
 const [x,y]=locate(m,o.ax,o.ay),[u,v]=locate(m,o.bx,o.by)
 const rx=(o.bx-o.ax)*m.w/100,ry=(o.by-o.ay)*m.h/100
 const length=Math.hypot(u-x,v-y)
 if(length<1||Math.hypot(rx,ry)<1)return 0
 const rest=Math.atan2(rx,ry),axis=Math.atan2(u-x,v-y)
 const w=TAU/o.period,damping=.48,free=w*Math.sqrt(1-damping*damping)
 const target=rest+.28*wrap(axis-rest)
 let angle=target
 if(live.continuous&&Number.isFinite(live.time)){
   const table=session.pendulums??=new Map()
   const stamp=[live.instance,session.doc.clipIndex,id,o.ax,o.ay,o.bx,o.by,o.period].join('/')
   let q=table.get(id)
   const dt=q?live.time-q.time:0
   if(!q||q.stamp!==stamp||dt<0||dt>.22||Math.hypot(q.x-x,q.y-y)>length*.48){
     q={stamp,x,y,target,angle,velocity:0,time:live.time}
     table.set(id,q)
   }else if(dt>0){
     const steps=Math.ceil(dt*180),h=dt/steps
     const vx=(x-q.x)/dt,vy=(y-q.y)/dt
     // Integrate with short time steps. Keeping a world velocity makes the
     // tip lag when the head accelerates and coast when it comes to rest.
     for(let i=1;i<=steps;i++){
       const goal=q.target+wrap(target-q.target)*i/steps
       const pivot=(vx*Math.cos(q.angle)-vy*Math.sin(q.angle))/length
       const force=w*w*Math.sin(goal-q.angle)-2*damping*w*(q.velocity-pivot)
       q.velocity=bound(q.velocity+h*force,8)
       q.angle=goal+bound(wrap(q.angle+h*(q.velocity-pivot)-goal),.48)
     }
     Object.assign(q,{x,y,target,time:live.time})
   }
   angle=q.angle
 }
 // An analytic impulse also works for single-frame CLI exports. Seeking,
 // loading or re-rendering a still can never manufacture velocity.
 const age=live.tapTime
 const kick=age!=null&&age>=0?1.75*Math.exp(-damping*w*age)*Math.sin(free*age):0
 const gain=o.amount/3
 return bound(gain*wrap(angle-axis)+kick*o.amount*.01,.32)
}
module.exports={turn}
