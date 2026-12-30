using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using BepInEx;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;
using SpaceCraft;
namespace Ossotron.BaseBuilder {
    [BepInPlugin("ossotron.planetcrafter.basecopy","Base Copy","0.2.2")]
    public sealed class Plugin:BaseUnityPlugin {
        enum Phase{Off,First,Second,Destination,Locked,Done}
        Phase phase=Phase.Off; string notice="",sourcePath="",slot="",stamp=""; int planet,turns,height; V corner,hit,locked; bool valid; Blueprint plan;
        SavedDataHandler saves; PlanetLoader loader; Camera cam;
        Color teal=new Color(.25f,.9f,.95f), gold=new Color(1,.8f,.18f), red=new Color(1,.28f,.22f);
        bool move=true; int overlaps,nearby,measured; float nextCheck; Box previewBounds;
        sealed class Shape {public Box box; public double volume; public bool measured;}
        readonly List<Shape> shapes=new List<Shape>();
        void Awake(){Logger.LogInfo("Base Copy 0.2.2 ready. F10 toggles selection. Move/Copy; originals never overwritten.");}
        static V Vec(Vector3 v){return new V(v.x,v.y,v.z);}
        static Vector3 U(V p){return new Vector3((float)p.x,(float)p.y,(float)p.z);}
        static string ReadStable(string path){using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){using(var sr=new StreamReader(f,Encoding.UTF8,true)){return sr.ReadToEnd();}}}
        static string ReadStamped(string path,out string stamp){string a=Stamp(path);string raw=ReadStable(path);stamp=Stamp(path);if(a!=stamp)throw new IOException("The save is changing. Try again.");return raw;}
        static string Stamp(string path){var info=new FileInfo(path);return info.Length+"@"+info.LastWriteTimeUtc.Ticks;}
        void Reset(){phase=Phase.Off;plan=null;notice="";sourcePath="";slot="";cam=null;loader=null;saves=null;turns=0;height=0;valid=false;move=true;shapes.Clear();overlaps=nearby=0;measured=0;nextCheck=0;}
        void StartSession(){
            Reset();phase=Phase.First; if(Application.version!="2.210")throw new InvalidOperationException("Game version 2.210 is required. Running: "+Application.version+".");
            saves=Managers.GetManager<SavedDataHandler>();loader=Managers.GetManager<PlanetLoader>();
            CheckWorld();slot=saves.GetCurrentSaveFileName();if(String.IsNullOrWhiteSpace(slot)||slot!=Path.GetFileName(slot)||slot.IndexOfAny(Path.GetInvalidFileNameChars())>=0)throw new IOException("Could not identify the local save slot.");
            sourcePath=Path.Combine(Application.persistentDataPath,slot+".json");if(!File.Exists(sourcePath))throw new IOException("Save your current world using the game menu first.");
            planet=loader.GetCurrentPlanetData().GetPlanetHash();notice="F8 switches mode. Uses the latest saved world.";
        }
        void CheckWorld(){
            var nm=NetworkManager.Singleton;
            if(nm==null||!nm.IsHost||nm.ConnectedClientsIds.Count!=1)throw new InvalidOperationException("Local single-player world only. Disconnect guests first.");
            if(saves==null||loader==null||!loader.GetIsInitialLoadingSequenceCompleted()||loader.GetCurrentPlanetData()==null||Camera.main==null)throw new InvalidOperationException("Load your world completely first.");
            if(sourcePath!=""&&(saves.GetCurrentSaveFileName()!=slot||loader.GetCurrentPlanetData().GetPlanetHash()!=planet))throw new InvalidOperationException("World or planet changed. Start a new selection.");
        }
        static Box Region(V a,V b){var r=new Box(a,b);r.lo.y-=2;r.hi.y+=6;return r;}
        void Point(Keyboard k){cam=Camera.main;valid=false;if(cam==null)return;
            if(k.leftShiftKey.isPressed||k.rightShiftKey.isPressed){var pm=Managers.GetManager<PlayersManager>();var player=pm==null?null:pm.GetActivePlayerController();if(player!=null){hit=Vec(player.transform.position);valid=true;}return;}
            var ray=cam.ViewportPointToRay(new Vector3(.5f,.5f,0)); RaycastHit h;
            if(Physics.Raycast(ray,out h,350f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){hit=Vec(h.point);valid=true;}
        }
        V Destination(V p){p.y+=height;return p;}
        void Update(){
            var k=Keyboard.current;if(k==null)return;
            try{
                if(k.f10Key.wasPressedThisFrame){if(phase!=Phase.Off){Reset();return;}try{StartSession();}catch(Exception e){phase=Phase.Done;throw new InvalidOperationException(e.Message);}return;}
                if(phase==Phase.Off||phase==Phase.Done)return;
                try{CheckWorld();}catch{phase=Phase.Done;throw;}Point(k);
                if(k.backspaceKey.wasPressedThisFrame){if(phase==Phase.Locked)phase=Phase.Destination;else{phase=Phase.First;plan=null;turns=0;height=0;}notice="";return;}
                bool ctrl=k.leftCtrlKey.isPressed||k.rightCtrlKey.isPressed;
                if(k.f8Key.wasPressedThisFrame&&(phase==Phase.First||phase==Phase.Second||ctrl)&&phase!=Phase.Locked) {move=!move;nextCheck=0;notice=move?"Move: the new save will contain the relocated base.":"Copy: the new save will contain both bases.";}
                if(phase==Phase.Destination){
                    if(k.f8Key.wasPressedThisFrame&&!ctrl){turns=(turns+1)&3;nextCheck=0;}
                    int step=k.leftCtrlKey.isPressed||k.rightCtrlKey.isPressed?10:1;
                    if(k.pageUpKey.wasPressedThisFrame)height=Math.Min(1000,height+step);
                    if(k.pageDownKey.wasPressedThisFrame)height=Math.Max(-1000,height-step);
                    if(valid&&Time.unscaledTime>=nextCheck){CheckDestination(Destination(hit));nextCheck=Time.unscaledTime+.15f;}
                }
                if(phase==Phase.Locked&&k.f9Key.wasPressedThisFrame){Export();return;}
                if(!k.f7Key.wasPressedThisFrame)return;
                if(!valid){notice="No point under the crosshair. Shift+F7 uses player position.";return;}
                if(phase==Phase.First){corner=hit;phase=Phase.Second;notice="Now select the opposite corner of the base.";return;}
                if(phase==Phase.Second){string s=ReadStamped(sourcePath,out stamp);sourceBox=Region(corner,hit);plan=new Blueprint(s,planet,sourceBox,PhysicalGrower);BuildPreview();phase=Phase.Destination;notice="Choose the destination. Yellow shows the base; the arrow shows its direction.";return;}
                if(phase==Phase.Destination){locked=Destination(hit);CheckDestination(locked);if(overlaps>0){notice="Destination occupied. Choose another point.";return;}phase=Phase.Locked;notice=move?"F9: relocate the base in a NEW save slot.":"F9: create a NEW save slot with both bases.";return;}
            }catch(Exception e){notice=e.Message;Logger.LogWarning("Base Copy: "+e.Message);if(saves==null||loader==null||Camera.main==null)phase=Phase.Done;}
        }
        void Export(){
            CheckWorld();
            // The saved snapshot is immutable once selected. If autosave changed it, re-read and account for inventory changes before confirmation.
            if(Stamp(sourcePath)!=stamp){ReloadChanged();return;}
            string now=DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");string name=(move?"BaseMove-":"BaseCopy-")+now;
            string output=Path.Combine(Application.persistentDataPath,name+".json");
            string result=move?plan.Move(locked,turns,name):plan.Copy(locked,turns,name);
            if(Stamp(sourcePath)!=stamp){ReloadChanged();return;}
            Blueprint.StoreNewSlot(output,result);
            phase=Phase.Done;notice="Done: "+name+". Return to the main menu and load this slot. Original save unchanged.";Logger.LogInfo("Created "+name+"; roots="+plan.roots.Count+", inventories="+plan.inventories.Count+", nested objects="+plan.StockCount+", placed dependents="+plan.dependentPositions.Count);
        }
        Box sourceBox;
        void ReloadChanged(){string s=ReadStamped(sourcePath,out stamp);plan=new Blueprint(s,planet,sourceBox,PhysicalGrower);BuildPreview();phase=Phase.Destination;notice="The world was saved again. Data refreshed; check placement and confirm again.";}
        static Box Combine(Box a,Box b){return new Box(new V(Math.Min(a.lo.x,b.lo.x),Math.Min(a.lo.y,b.lo.y),Math.Min(a.lo.z,b.lo.z)),new V(Math.Max(a.hi.x,b.hi.x),Math.Max(a.hi.y,b.hi.y),Math.Max(a.hi.z,b.hi.z)));}
        static Box TransformBox(Box box,V anchor,V dest,int turns){return new Box(V.Transform(box.lo,anchor,dest,turns),V.Transform(box.hi,anchor,dest,turns));}
        static bool PhysicalGrower(string id){
            if(Blueprint.KnownPhysicalGrower(id))return true;
            var group=GroupsHandler.GetGroupViaId(id);var prefab=group==null?null:group.GetAssociatedGameObject();
            return prefab!=null&&prefab.GetComponentInChildren<MachineGrowerVegetationHarvestable>(true)!=null;
        }
        void BuildPreview(){
            shapes.Clear();measured=0;nextCheck=0;previewBounds=plan.selectedBounds;
            foreach(int id in plan.roots){
                V p=plan.pos[id];bool found=false;Box b=new Box(new V(p.x-.35,p.y-.15,p.z-.35),new V(p.x+.35,p.y+.5,p.z+.35));
                try {
                    var handler=WorldObjectsHandler.Instance;var obj=handler==null?null:handler.GetWorldObjectViaId(id);var go=obj==null?null:obj.GetGameObject();
                    if(go!=null){
                        Vector3 shift=U(p)-go.transform.position;
                        foreach(var r in go.GetComponentsInChildren<Renderer>(false)){
                            if(!r.enabled||!(r is MeshRenderer||r is SkinnedMeshRenderer))continue;
                            var q=r.bounds;if(q.size.sqrMagnitude<.0001f||q.size.sqrMagnitude>40000f)continue;
                            var rbox=new Box(Vec(q.min+shift),Vec(q.max+shift));
                            b=found?Combine(b,rbox):rbox;found=true;
                        }
                    }
                }catch(Exception){/* Streaming can hide a GameObject. Its saved centre is still shown. */}
                if(found)measured++;
                previewBounds=Combine(previewBounds,b);
                shapes.Add(new Shape{box=b,volume=(b.hi.x-b.lo.x)*(b.hi.y-b.lo.y)*(b.hi.z-b.lo.z),measured=found});
            }
            foreach(var crop in plan.dependentPositions.Values){
                var b=new Box(new V(crop.x-.3,crop.y-.3,crop.z-.3),new V(crop.x+.3,crop.y+.3,crop.z+.3));
                previewBounds=Combine(previewBounds,b);shapes.Add(new Shape{box=b,volume=.216,measured=false});
            }
            shapes.Sort((a,b)=>b.volume.CompareTo(a.volume));
        }
        void CheckDestination(V dest){
            overlaps=plan.OverlapCount(dest,turns,move);
            nearby=plan.OverlapCount(TransformBox(previewBounds,plan.anchor,dest,turns),move);
        }
        void OnGUI(){
            if(phase==Phase.Off)return;
            if(cam!=null&&Event.current.type==EventType.Repaint){
                if(phase==Phase.Second&&valid){DrawBox(Region(corner,hit),teal,3);DrawMarker(corner,teal,7);DrawMarker(hit,teal,7);}
                if(plan!=null&&(phase==Phase.Destination||phase==Phase.Locked)){
                    DrawBox(previewBounds,teal,2);
                    WorldLabel(new V(plan.anchor.x,previewBounds.hi.y+.6,plan.anchor.z),move?"SOURCE BASE · to be moved":"SOURCE BASE",teal);
                    if(phase==Phase.Locked||valid){
                        var b=phase==Phase.Locked?locked:Destination(hit);var bound=TransformBox(previewBounds,plan.anchor,b,turns);
                        var c=overlaps>0?red:gold;
                        DrawBox(bound,c,3);DrawFloor(bound,c);
                        // Largest real object envelopes first; no ghost GameObjects, materials or physics are created.
                        Color inner=new Color(c.r,c.g,c.b,.72f);
                        for(int i=0;i<Math.Min(96,shapes.Count);i++)DrawBox(TransformBox(shapes[i].box,plan.anchor,b,turns),inner,1.3f);
                        int stride=Math.Max(1,(plan.roots.Count+219)/220);
                        for(int j=0;j<plan.roots.Count;j+=stride)DrawMarker(V.Transform(plan.pos[plan.roots[j]],plan.anchor,b,turns),c,3);
                        DrawOrientation(b,c);
                        var floorPoint=new V(b.x,b.y-height,b.z);
                        if(height!=0){DrawSegment(floorPoint,b,c,3);DrawMarker(floorPoint,c,7);}
                        WorldLabel(new V(b.x,bound.hi.y+.65,b.z),(move?"MOVE":"COPY")+"  ·  "+plan.roots.Count+" objects",c);
                    }
                }
            }
            float w=Mathf.Min(Screen.width-20,595);GUILayout.BeginArea(new Rect(12,65,w,345),GUI.skin.box);
            GUILayout.Label("<b>BASE BUILDER 0.2.2</b>   ·   "+(move?"MOVE":"COPY"));
            if(phase==Phase.First||phase==Phase.Second)GUILayout.Label("F8: switch Move / Copy");
            if(phase==Phase.First)GUILayout.Label("1/3  Aim at the first corner and press F7.");
            if(phase==Phase.Second)GUILayout.Label("2/3  Aim at the opposite corner and press F7.\nHeight: lower corner −2 m to upper corner +6 m.");
            if(phase==Phase.Destination)GUILayout.Label("3/3  Aim at the destination → F7. F8: rotate. Ctrl+F8: switch mode.\nPgUp/PgDn: height ±1 m (Ctrl: ±10 m).");
            if(phase==Phase.Locked)GUILayout.Label("Destination locked. F9: create new save. Backspace: go back.");
            if(plan!=null&&(phase==Phase.Destination||phase==Phase.Locked)){
                GUILayout.Label("Objects: "+plan.roots.Count+"   Inventories: "+plan.inventories.Count+"   Stored items: "+plan.StockCount);
                var b=phase==Phase.Locked?locked:Destination(hit);Box q=TransformBox(previewBounds,plan.anchor,b,turns);
                GUILayout.Label(String.Format(V.CI,"Size ≈ {0:0.0} × {1:0.0} × {2:0.0} m  ·  Rotation {3}°  ·  ΔH {4:+0;-0;0} m",q.hi.x-q.lo.x,q.hi.y-q.lo.y,q.hi.z-q.lo.z,turns*90,height));
                GUILayout.Label(String.Format(V.CI,"Base elevation: {0:0.0}   ·   Measured bounds: {1}/{2}",q.lo.y,measured,plan.roots.Count));
                Color old=GUI.contentColor;GUI.contentColor=teal;GUILayout.Label("■ Source base");GUI.contentColor=overlaps>0?red:gold;GUILayout.Label(!valid&&phase!=Phase.Locked?"■ No point under the crosshair":overlaps>0?"■ OCCUPIED: "+overlaps+" objects":nearby>0?"■ Nearby: "+nearby+" objects: check placement":"■ Clear of other object centres");GUI.contentColor=old;
            }
            GUILayout.Label(notice);GUILayout.Label("Shift+F7: player position. F10: close.");GUILayout.EndArea();
        }
        void DrawFloor(Box b,Color color){
            double x=b.hi.x-b.lo.x,z=b.hi.z-b.lo.z;
            double step=Math.Max(1,Math.Ceiling(Math.Max(x,z)/14));
            var c=new Color(color.r,color.g,color.b,.35f);
            for(double i=b.lo.x+step;i<b.hi.x;i+=step)DrawSegment(new V(i,b.lo.y,b.lo.z),new V(i,b.lo.y,b.hi.z),c,1);
            for(double i=b.lo.z+step;i<b.hi.z;i+=step)DrawSegment(new V(b.lo.x,b.lo.y,i),new V(b.hi.x,b.lo.y,i),c,1);
        }
        void DrawOrientation(V dest,Color c){
            var origin=plan.anchor;
            double length=Math.Max(2,Math.Max(previewBounds.hi.x-previewBounds.lo.x,previewBounds.hi.z-previewBounds.lo.z)*.22);
            V start=new V(origin.x,previewBounds.lo.y+.1,origin.z);V end=new V(start.x,start.y,start.z+length);
            Action<V,V> line=(a,b)=>DrawSegment(V.Transform(a,origin,dest,turns),V.Transform(b,origin,dest,turns),c,3);
            line(start,end);line(end,new V(end.x-length*.24,end.y,end.z-length*.27));line(end,new V(end.x+length*.24,end.y,end.z-length*.27));
        }
        void DrawMarker(V p,Color c,float size){Vector3 q=cam.WorldToScreenPoint(U(p));if(q.z<=cam.nearClipPlane||q.x<0||q.x>Screen.width||q.y<0||q.y>Screen.height)return;var old=GUI.color;GUI.color=c;GUI.DrawTexture(new Rect(q.x-size/2,Screen.height-q.y-size/2,size,size),Texture2D.whiteTexture);GUI.color=old;}
        void WorldLabel(V p,string label,Color c){var q=cam.WorldToScreenPoint(U(p));if(q.z<=cam.nearClipPlane||q.x<0||q.x>Screen.width||q.y<0||q.y>Screen.height)return;var old=GUI.contentColor;GUI.contentColor=c;GUI.Box(new Rect(Mathf.Clamp(q.x-145,0,Math.Max(0,Screen.width-290)),Screen.height-q.y-25,290,25),label);GUI.contentColor=old;}
        void DrawBox(Box b,Color color,float width){
            var v=new V[8];for(int i=0;i<8;i++)v[i]=new V((i&1)==0?b.lo.x:b.hi.x,(i&2)==0?b.lo.y:b.hi.y,(i&4)==0?b.lo.z:b.hi.z);
            for(int i=0;i<8;i++)foreach(int bit in new[]{1,2,4})if((i&bit)==0)DrawSegment(v[i],v[i|bit],color,width);
        }
        void DrawSegment(V p,V q,Color c,float width){
            Vector3 a=U(p),b=U(q);var t=cam.transform;float za=Vector3.Dot(a-t.position,t.forward),zb=Vector3.Dot(b-t.position,t.forward),n=cam.nearClipPlane+.015f;
            if(za<n&&zb<n)return;
            if(za<n)a=Vector3.Lerp(a,b,(n-za)/(zb-za));else if(zb<n)b=Vector3.Lerp(b,a,(n-zb)/(za-zb));
            Vector3 aa=cam.WorldToScreenPoint(a),bb=cam.WorldToScreenPoint(b);
            Vector2 s=new Vector2(aa.x,Screen.height-aa.y),e=new Vector2(bb.x,Screen.height-bb.y),d=e-s;
            float lo=0,hi=1;if(!Clip(-d.x,s.x,ref lo,ref hi)||!Clip(d.x,Screen.width-s.x,ref lo,ref hi)||!Clip(-d.y,s.y,ref lo,ref hi)||!Clip(d.y,Screen.height-s.y,ref lo,ref hi))return;
            Line(s+d*lo,s+d*hi,c,width);
        }
        static bool Clip(float p,float q,ref float lo,ref float hi){if(Math.Abs(p)<.00001f)return q>=0;float r=q/p;if(p<0){if(r>hi)return false;lo=Math.Max(lo,r);}else{if(r<lo)return false;hi=Math.Min(hi,r);}return true;}
        static void Line(Vector2 a,Vector2 b,Color c,float width){var d=b-a;if(d.sqrMagnitude<1)return;var m=GUI.matrix;var old=GUI.color;GUI.color=c;GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg,a);GUI.DrawTexture(new Rect(a.x,a.y-width*.5f,d.magnitude,width),Texture2D.whiteTexture);GUI.matrix=m;GUI.color=old;}
    }
}
