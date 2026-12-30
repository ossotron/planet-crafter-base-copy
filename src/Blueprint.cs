using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Ossotron.BaseBuilder {
    // All operations are pure until StoreNewSlot publishes a new, non-existing file.
    internal struct V {
        internal double x,y,z;
        internal V(double X,double Y,double Z){x=X;y=Y;z=Z;}
        internal static readonly CultureInfo CI=CultureInfo.InvariantCulture;
        internal static double[] Parts(string s,int n) {
            var a=s.Split(','); if(a.Length!=n) throw new InvalidDataException("Invalid "+n+"-component vector.");
            return a.Select(t=>{double q;if(!double.TryParse(t,NumberStyles.Float,CI,out q)||double.IsNaN(q)||double.IsInfinity(q)||Math.Abs(q)>1e8) throw new InvalidDataException("Non-finite or out-of-range coordinate."); return q;}).ToArray();
        }
        internal static V Parse(string s){var a=Parts(s,3);return new V(a[0],a[1],a[2]);}
        internal static string F(double d){return (Math.Abs(d)<1e-10?0:d).ToString("R",CI);}
        public override string ToString(){return F(x)+","+F(y)+","+F(z);}
        internal static V Transform(V p,V a,V b,int turns){double X=p.x-a.x,Z=p.z-a.z; switch(turns&3){case 1:return new V(b.x+Z,b.y+p.y-a.y,b.z-X);case 2:return new V(b.x-X,b.y+p.y-a.y,b.z-Z);case 3:return new V(b.x-Z,b.y+p.y-a.y,b.z+X);default:return new V(b.x+X,b.y+p.y-a.y,b.z+Z);}}
        internal static string TurnRotation(string s,int turns){
            if((turns&3)==0) return s;
            var q=String.IsNullOrEmpty(s)?new double[]{0,0,0,1}:Parts(s,4);
            var mag=q.Sum(k=>k*k); if(mag<1e-14) q=new double[]{0,0,0,1};
            else if(Math.Abs(mag-1)>0.05) throw new InvalidDataException("Unexpected non-unit object rotation.");
            var angle=(turns&3)*Math.PI/4; var c=Math.Cos(angle);var h=Math.Sin(angle);
            return string.Join(",",new[]{c*q[0]+h*q[2],c*q[1]+h*q[3],c*q[2]-h*q[0],c*q[3]-h*q[1]}.Select(F));
        }
    }
    internal struct Box {
        internal V lo,hi;
        internal Box(V a,V b){lo=new V(Math.Min(a.x,b.x),Math.Min(a.y,b.y),Math.Min(a.z,b.z));hi=new V(Math.Max(a.x,b.x),Math.Max(a.y,b.y),Math.Max(a.z,b.z));}
        internal bool Has(V v){return v.x>=lo.x-.001 && v.y>=lo.y-.001 && v.z>=lo.z-.001 && v.x<=hi.x+.001 && v.y<=hi.y+.001 && v.z<=hi.z+.001;}
    }
    internal sealed class Blueprint {
        internal readonly string[] chunks;
        internal readonly Dictionary<int,JObject> wo,inv;
        internal readonly List<int> roots=new List<int>();
        internal readonly Dictionary<int,V> pos=new Dictionary<int,V>();
        internal readonly Dictionary<int,V> dependentPositions=new Dictionary<int,V>();
        internal readonly HashSet<int> objects=new HashSet<int>(),inventories=new HashSet<int>();
        internal readonly HashSet<int> players=new HashSet<int>(),ownedItems=new HashSet<int>(),eventItems=new HashSet<int>();
        internal readonly int planet;
        internal readonly V anchor;
        internal readonly Box selectedBounds;
        internal int StockCount {get {return objects.Count-roots.Count;}}
        static InvalidDataException Bad(string msg){return new InvalidDataException(msg);}
        static readonly HashSet<string> woKeys=new HashSet<string>("id gId liId siIds liGrps pos rot planet liPlanet pnls color text grwth set trtInd trtVal hunger count linkedWo".Split(' '));
        static readonly HashSet<string> invKeys=new HashSet<string>("id woIds size demandGrps supplyGrps priority".Split(' '));
        static int I(JObject o,string k){var v=o[k]; if(v==null||v.Type==JTokenType.Null)return 0; if(v.Type!=JTokenType.Integer)throw Bad("Unexpected field "+k);return checked((int)v);}
        static string S(JObject o,string k){return (string)o[k]??"";}
        static IEnumerable<int> Ids(string text){if(String.IsNullOrWhiteSpace(text)) yield break; foreach(var t in text.Split(',')){int id; if(!int.TryParse(t.Trim(),NumberStyles.Integer,V.CI,out id)||id<=0)throw Bad("Invalid item / inventory reference: "+t); yield return id;}}
        static IEnumerable<int> Links(JObject o){var main=I(o,"liId");if(main<0)throw Bad("Negative inventory ID."); if(main>0)yield return main;foreach(int i in Ids(S(o,"siIds")))yield return i;}
        static JObject ParseRow(string raw){using(var r=new JsonTextReader(new StringReader(raw))){r.DateParseHandling=DateParseHandling.None; var row=JObject.Load(r,new JsonLoadSettings{DuplicatePropertyNameHandling=DuplicatePropertyNameHandling.Error}); if(r.Read())throw Bad("Extra JSON tokens in save record.");return row;}}
        static IEnumerable<JObject> Rows(string text){return text.Split('|').Where(s=>!String.IsNullOrWhiteSpace(s)).Select(ParseRow);}
        static Dictionary<int,JObject> Index(string section){var map=new Dictionary<int,JObject>();foreach(var o in Rows(section)){int id=I(o,"id");if(id<=0||map.ContainsKey(id))throw Bad("Invalid or duplicate ID: "+id);map.Add(id,o);}return map;}
        internal static bool KnownPhysicalGrower(string id){return id=="VegetableGrower1"||id=="AlgaeGenerator1";}
        internal Blueprint(string original,int currentPlanet,Box region,Func<string,bool> physicalGrower=null) {
            planet=currentPlanet; chunks=original.Split('@');
            if(chunks.Length!=11 || !String.IsNullOrWhiteSpace(chunks[10]))throw Bad("Unsupported save layout (expected 2.210).");
            var meta=Rows(chunks[8]).Single(); if(S(meta,"version")!="2.210")throw Bad("Save was not written by 2.210. Save in game, then retry.");
            wo=Index(chunks[3]); inv=Index(chunks[4]);
            foreach(var p in Rows(chunks[2])){players.Add(I(p,"inventoryId"));players.Add(I(p,"equipmentId"));}
            foreach(var e in Rows(chunks[9]))foreach(string k in new[]{"woIdsGenerated","woIdsDropped"})foreach(int i in Ids(S(e,k)))eventItems.Add(i);
            foreach(var inventory in inv.Values)foreach(int i in Ids(S(inventory,"woIds")))ownedItems.Add(i);
            foreach(var row in wo){var o=row.Value; string coord=S(o,"pos"); if(I(o,"planet")!=planet || coord.Length==0 || ownedItems.Contains(row.Key))continue;
                V v=V.Parse(coord);pos.Add(row.Key,v);
                if(row.Key<200000000 || eventItems.Contains(row.Key) || !region.Has(v))continue;
                roots.Add(row.Key);
            }
            if(roots.Count==0)throw Bad("Selection has no placed objects. Include their centres and save your world.");
            var data=roots.Select(i=>pos[i]).ToList();
            var min=new V(data.Min(t=>t.x),data.Min(t=>t.y),data.Min(t=>t.z));var max=new V(data.Max(t=>t.x),data.Max(t=>t.y),data.Max(t=>t.z)); selectedBounds=new Box(min,max);anchor=new V((min.x+max.x)/2,min.y,(min.z+max.z)/2);
            var queue=new Queue<int>(roots);
            while(queue.Count>0){
                int id=queue.Dequeue();if(!objects.Add(id))continue;
                JObject o;if(!wo.TryGetValue(id,out o))throw Bad("Missing item #"+id+"; nothing written.");
                if(o.Properties().Any(p=>!woKeys.Contains(p.Name)))throw Bad("Unsupported metadata on "+S(o,"gId"));
                if(I(o,"liPlanet")!=0&&I(o,"liPlanet")!=planet)throw Bad("Interplanetary link on "+S(o,"gId")+"; exclude this object.");
                if(eventItems.Contains(id))throw Bad("Mission/wreck object reference #"+id);
                foreach(int i in Links(o)){
                    if(players.Contains(i))throw Bad("Selection links to a player inventory.");
                    if(!inventories.Add(i))continue;
                    JObject list;if(!inv.TryGetValue(i,out list))throw Bad("Missing inventory #"+i);
                    if(list.Properties().Any(p=>!invKeys.Contains(p.Name)))throw Bad("Unsupported inventory metadata.");
                    foreach(int child in Ids(S(list,"woIds")))queue.Enqueue(child);
                }
            }
            // The native MachineGrowerVegetationHarvestable stores instantiated, positioned crops
            // in secondary inventories. Primary inventory items can retain stale pos on disk;
            // do not translate those. The plugin checks the actual group's prefab component.
            var physicalOwner=physicalGrower??KnownPhysicalGrower;
            foreach(int root in roots){
                var owner=wo[root];
                if(!physicalOwner(S(owner,"gId")))continue;
                foreach(int i in Ids(S(owner,"siIds")))foreach(int child in Ids(S(inv[i],"woIds"))){
                    var o=wo[child];string coord=S(o,"pos");if(coord.Length==0)continue;
                    if(I(o,"planet")!=planet)throw Bad("A positioned growable is linked from another planet.");
                    if(dependentPositions.ContainsKey(child))throw Bad("A positioned growable is linked more than once.");
                    dependentPositions.Add(child,V.Parse(coord));
                }
            }
            foreach(var entry in wo){int linked=I(entry.Value,"linkedWo");bool inside=objects.Contains(entry.Key);
                if(linked!=0 && (inside!=objects.Contains(linked)))throw Bad("External link at "+S(entry.Value,"gId")+" (#"+entry.Key+"). Adjust selection.");
                if(!inside&&Links(entry.Value).Any(inventories.Contains))throw Bad("A selected inventory is shared with an object outside the selection.");
            }
            foreach(var entry in inv)if(!inventories.Contains(entry.Key)&&Ids(S(entry.Value,"woIds")).Any(objects.Contains))throw Bad("External inventory references a selected object.");
        }
        internal static string Append(string section,List<JObject> rows){
            if(rows.Count==0)return section;
            string trimmed=section.TrimEnd();string tail=section.Substring(trimmed.Length);
            return trimmed+(String.IsNullOrWhiteSpace(trimmed)?"":"|\n")+string.Join("|\n",rows.Select(x=>x.ToString(Formatting.None)))+tail;
        }
        internal Box DestinationBounds(V destination,int turns){
            return new Box(V.Transform(selectedBounds.lo,anchor,destination,turns),V.Transform(selectedBounds.hi,anchor,destination,turns));
        }
        internal int OverlapCount(V destination,int turns,bool move){
            return OverlapCount(DestinationBounds(destination,turns),move);
        }
        internal int OverlapCount(Box destination,bool move){
            return pos.Count(e=>e.Key>=200000000 && (!move||!objects.Contains(e.Key)) && destination.Has(e.Value));
        }
        void ValidateTarget(V destination,int turns,string label,bool move){
            if(label.IndexOfAny(new[]{'@','|'})>=0)throw Bad("Unsafe slot name.");
            if(OverlapCount(destination,turns,move)>0)throw Bad("Destination overlaps placed objects. Choose more open space.");
        }
        void SetLocation(JObject o,int id,V destination,int turns) {
            o["pos"]=V.Transform(dependentPositions.ContainsKey(id)?dependentPositions[id]:pos[id],anchor,destination,turns).ToString();
            if((turns&3)!=0)o["rot"]=V.TurnRotation(S(o,"rot"),turns);
        }
        string[] SlotChunks(string label){
            var output=(string[])chunks.Clone();
            var meta=Rows(chunks[8]).Single();meta["saveDisplayName"]=label;output[8]="\r"+meta.ToString(Formatting.None)+"\r";
            return output;
        }
        internal string Move(V destination,int turns,string label){
            ValidateTarget(destination,turns,label,true);
            var ids=new HashSet<int>(roots);ids.UnionWith(dependentPositions.Keys);
            // Preserve all unrelated rows byte-for-byte, including linked inventory records, item IDs and order.
            var rows=chunks[3].Split('|');
            for(int j=0;j<rows.Length;j++){
                var raw=rows[j];if(String.IsNullOrWhiteSpace(raw))continue;
                var row=ParseRow(raw);int id=I(row,"id");
                if(!ids.Contains(id))continue;
                SetLocation(row,id,destination,turns);
                var start=raw.Length-raw.TrimStart().Length;
                var end=raw.TrimEnd().Length;
                rows[j]=raw.Substring(0,start)+row.ToString(Formatting.None)+raw.Substring(end);
            }
            var output=SlotChunks(label);output[3]=String.Join("|",rows);
            return String.Join("@",output);
        }
        internal string Copy(V destination,int turns,string label){
            ValidateTarget(destination,turns,label,false);
            var om=new Dictionary<int,int>();var im=new Dictionary<int,int>();
            var bookedWO=new HashSet<int>(wo.Keys);bookedWO.UnionWith(ownedItems);bookedWO.UnionWith(eventItems);bookedWO.UnionWith(wo.Values.Select(x=>I(x,"linkedWo")));
            var bookedInv=new HashSet<int>(inv.Keys);bookedInv.UnionWith(players);foreach(var o in wo.Values)bookedInv.UnionWith(Links(o));
            int next=201000000;
            foreach(int id in objects.OrderBy(i=>i)){while(bookedWO.Contains(next))next++;if(next>209999998)throw Bad("No free world object IDs.");om.Add(id,next++);}
            int nextInv=1+inv.Keys.Where(i=>i<9999999).DefaultIfEmpty(0).Max();
            foreach(int id in inventories.OrderBy(i=>i)){while(bookedInv.Contains(nextInv))nextInv++;if(nextInv>=9999999)throw Bad("No free inventory IDs.");im.Add(id,nextInv++);}
            var newObj=new List<JObject>();var newInv=new List<JObject>();var rootIds=new HashSet<int>(roots);
            foreach(int id in objects.OrderBy(i=>i)){
                var o=(JObject)wo[id].DeepClone();o["id"]=om[id];int i=I(o,"liId"),w=I(o,"linkedWo");if(i!=0)o["liId"]=im[i];if(w!=0)o["linkedWo"]=om[w];
                if(S(o,"siIds").Length!=0)o["siIds"]=String.Join(",",Ids(S(o,"siIds")).Select(k=>im[k].ToString(V.CI)));
                if(rootIds.Contains(id)||dependentPositions.ContainsKey(id))SetLocation(o,id,destination,turns);
                newObj.Add(o);
            }
            foreach(int id in inventories.OrderBy(i=>i)){var o=(JObject)inv[id].DeepClone();o["id"]=im[id];o["woIds"]=String.Join(",",Ids(S(o,"woIds")).Select(k=>om[k].ToString(V.CI)));newInv.Add(o);}
            var outChunks=SlotChunks(label);outChunks[3]=Append(chunks[3],newObj);outChunks[4]=Append(chunks[4],newInv);
            return String.Join("@",outChunks);
        }
        internal static void StoreNewSlot(string path,string content){
            if(File.Exists(path))throw Bad("Slot already exists.");
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){var b=new System.Text.UTF8Encoding(false).GetBytes(content);f.Write(b,0,b.Length);f.Flush(true);}if(!String.Equals(File.ReadAllText(temp),content,StringComparison.Ordinal))throw Bad("Write verification failed.");File.Move(temp,path);}
            finally{if(File.Exists(temp))File.Delete(temp);}
        }
    }
}
