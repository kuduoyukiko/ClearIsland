using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Interop;
using R=System.Drawing.Rectangle;
partial class Island {
 readonly Dictionary<Float,R> shifted=new Dictionary<Float,R>();
 R reservedBar;
 static bool Vacancy(R box,R area,List<R> blocked,int gap,out R result){
  result=box;
  if(!blocked.Any(box.IntersectsWith))return true;
  foreach(int space in new[]{gap,0}){
   var xs=new HashSet<int>{box.Left,area.Left,area.Right-box.Width};
   var ys=new HashSet<int>{box.Top,area.Top,area.Bottom-box.Height};
   foreach(var x in blocked){
    xs.Add(x.Left-box.Width-space);xs.Add(x.Right+space);
    ys.Add(x.Top-box.Height-space);ys.Add(x.Bottom+space);
   }
   double best=double.MaxValue;
   foreach(int x in xs)foreach(int y in ys){
    var p=new R(x,y,box.Width,box.Height);if(!area.Contains(p))continue;
    double dx=x-box.X,dy=y-box.Y,d=dx*dx+dy*dy;
    if(d>=best)continue;
    var padded=p;padded.Inflate(space,space);
    bool clear=true;foreach(var b in blocked)if(padded.IntersectsWith(b)){clear=false;break;}
    if(clear){best=d;result=p;}
   }
   if(best!=double.MaxValue)return true;
  }
  return false;
 }
 bool AvoidCards(int dx,int dy,R size){
  var blocked=new List<R>{reservedBar};
  foreach(var pair in origins){var r=pair.Value;r.Offset(dx,dy);blocked.Add(resize?size:r);}
  var pending=new List<List<Float>>();
  var seen=new HashSet<Float>();
  foreach(var f in targets.Keys){
   if(!seen.Add(f))continue;
   var unit=new List<Float>{f};
   if(!string.IsNullOrEmpty(f.pos.group))foreach(var t in targets.Keys)
    if(t.pos.group==f.pos.group&&seen.Add(t))unit.Add(t);
   bool hit=false;
   foreach(var t in unit)if(blocked.Any(targets[t].IntersectsWith)){hit=true;break;}
   if(hit)pending.Add(unit);else foreach(var t in unit)blocked.Add(targets[t]);
  }
  var plan=new Dictionary<Float,R>();
  foreach(var unit in pending.OrderByDescending(u=>u.Sum(t=>(long)targets[t].Width*targets[t].Height))){
   var box=targets[unit[0]];foreach(var t in unit)box=R.Union(box,targets[t]);
   R slot;
   R oldSlot;
   int gap=Math.Max(2,(int)Math.Round(10*factor));
   bool reuse=shifted.TryGetValue(unit[0],out oldSlot);
   slot=box;
   if(reuse){
    slot.Offset(oldSlot.X-targets[unit[0]].X,oldSlot.Y-targets[unit[0]].Y);
    var pad=slot;pad.Inflate(gap,gap);
    reuse=moveArea.Contains(slot)&&!blocked.Any(pad.IntersectsWith);
   }
   if(!reuse&&!Vacancy(box,moveArea,blocked,gap,out slot))return false;
   foreach(var t in unit){
    var r=targets[t];r.Offset(slot.Left-box.Left,slot.Top-box.Top);plan[t]=r;blocked.Add(r);
   }
  }
  foreach(var f in targets.Keys){
   R now,old;
   if(!plan.TryGetValue(f,out now))now=targets[f];
   if(!shifted.TryGetValue(f,out old))old=targets[f];
   if(now==old)continue;
   f.cx=now.Left+now.Width/2;f.cy=now.Top;
   SetWindowPos(handles[f],IntPtr.Zero,now.Left,now.Top,0,0,0x215);
  }
  shifted.Clear();foreach(var kv in plan)shifted.Add(kv.Key,kv.Value);
  if(snapCard!=null&&shifted.ContainsKey(snapCard))snapCard=null;
  return true;
 }
 void TestAvoid(Float a,Float b){
  var x=Bounds(a);var y=Bounds(b);
  BeginMove(a,false,true);MoveCard(y.X-x.X,y.Y-x.Y);
  if(Bounds(a).IntersectsWith(Bounds(b))||Bounds(b)==y||!moveArea.Contains(Bounds(b)))throw new Exception("collision preview");
  MoveCard(0,0);if(Bounds(b)!=y)throw new Exception("collision restore");
  MoveCard(y.X-x.X,y.Y-x.Y);FinishMove(true);
  if(Bounds(a).IntersectsWith(Bounds(b))||Bounds(b)==y)throw new Exception("collision saved");
  a.pos.x=b.pos.x=-1;Position();
  var third=sequence.First(t=>t.key!="岛"&&t!=a&&t!=b&&t.w.IsVisible);
  a.pos.group=b.pos.group="avoid-test";
  var u=Bounds(a);var v=Bounds(b);var w=Bounds(third);
  BeginMove(third,false,false);MoveCard(u.X-w.X,u.Y-w.Y);
  var afterA=Bounds(a);var afterB=Bounds(b);
  if(afterA==u||afterA.IntersectsWith(Bounds(third))||afterB.IntersectsWith(Bounds(third))||afterA.X-u.X!=afterB.X-v.X||afterA.Y-u.Y!=afterB.Y-v.Y)throw new Exception("collision group");
  FinishMove(false);a.pos.group=b.pos.group=null;
  if(Bounds(a)!=u||Bounds(b)!=v)throw new Exception("collision cancel");
  var area=new R(-800,0,800,500);var edge=new R(-200,0,200,100);
  var list=new List<R>{edge,new R(-400,0,200,100),new R(-200,100,200,100)};
  R dest;if(!Vacancy(edge,area,list,10,out dest)||!area.Contains(dest)||list.Any(dest.IntersectsWith))throw new Exception("collision edge");
  if(Vacancy(edge,edge,list,10,out dest))throw new Exception("collision full");
 }
}