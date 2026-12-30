using System; using System.IO; using System.Linq; using System.Globalization; using System.Collections.Generic; using Newtonsoft.Json; using Newtonsoft.Json.Linq;
namespace Ossotron.BaseBuilder {
class Tests {
 static int n;
 static void T(bool ok,string name){if(!ok)throw new Exception(name);n++;}
 static void Refuses(Action f,string name){try{f();}catch(InvalidDataException){n++;return;}throw new Exception("Did not refuse "+name);}
 static string Rows(params JObject[] a){return "\r"+string.Join("|\n",a.Select(x=>x.ToString(Formatting.None)))+"\r";}
 static JObject O(string s){return JObject.Parse(s);}
 static readonly Box area=new Box(new V(-1,-1,-1),new V(12,10,12));
 static string Fixture(){return string.Join("@",new[]{
  Rows(O("{'terraTokens':812}")),Rows(O("{'planetId':'Prime','unitWaterLevel':234.567}")),
  Rows(O("{'id':18446744073709551615,'inventoryId':1,'equipmentId':2}")),
  Rows(O("{'id':201000000,'gId':'Room','pos':'2,2,2','rot':'0,0,0,1','planet':55,'pnls':'1,2,3'}"),
       O("{'id':201000001,'gId':'Container','pos':'8,2,4','rot':'0,0,0,1','planet':55,'text':'Иридий','liId':5,'siIds':'6','color':'1,0,1,1','linkedWo':201000000}"),
       O("{'id':201000002,'gId':'DNASequence','liId':7,'grwth':83,'trtVal':12345}"),O("{'id':100099999,'gId':'Iron'}"),O("{'id':201000004,'gId':'Ball','set':7}"),
       O("{'id':101010101,'gId':'SceneRock','pos':'3,2,3','planet':55}"),O("{'id':201001010,'gId':'OtherPlanet','pos':'3,2,3','planet':77}")),
  Rows(O("{'id':1,'woIds':'','size':20}"),O("{'id':2,'woIds':'','size':8}"),O("{'id':5,'woIds':'201000002,100099999','size':10,'demandGrps':'Iron','supplyGrps':'Cobalt','priority':5}"),O("{'id':6,'woIds':'','size':1}"),O("{'id':7,'woIds':'201000004','size':2}")),
  Rows(O("{'craftedObjects':350}")),"\r\r","\r\r",Rows(O("{'saveDisplayName':'Old','mode':'Standard','version':'2.210','worldSeed':4294967295}")),"\r\r",""});}
 static void Main(){
  var src=Fixture(); var p=new Blueprint(src,55,area);T(p.roots.Count==2,"two roots");T(p.objects.Count==5,"item graph");T(p.inventories.Count==3,"subinventory");var target=new V(100,45,200);var r=p.Copy(target,1,"New");var a=src.Split('@');var b=r.Split('@');
  for(int i=0;i<11;i++)if(i!=3&&i!=4&&i!=8)T(a[i]==b[i],"unchanged chunk "+i);
  T(b[3].StartsWith(a[3].TrimEnd()+"|\n"),"original world records preserved");T(b[4].StartsWith(a[4].TrimEnd()+"|\n"),"original inventories preserved");T(b[2].Contains("18446744073709551615"),"ulong precision");T(b[8].Contains("4294967295"),"uint precision");
  var p2=new Blueprint(r,55,new Box(new V(98,44,190),new V(103,46,210)));T(p2.roots.Count==2,"two new roots after readback");T(!p.objects.Overlaps(p2.objects),"all new IDs unique");T(!p.inventories.Overlaps(p2.inventories),"inventories independent");
  var box=p2.roots.Select(i=>p2.wo[i]).Single(x=>(string)x["gId"]=="Container"); var room=p2.roots.Select(i=>p2.wo[i]).Single(x=>(string)x["gId"]=="Room");
  T((int)box["linkedWo"]==(int)room["id"],"new internal link");T((string)room["pnls"]=="1,2,3","room panels");T((string)box["text"]=="Иридий"&&(string)box["color"]=="1,0,1,1","label/color");T((string)box["pos"]=="101,45,197","yaw/translation");double[] q=V.Parts((string)box["rot"],4);T(Math.Abs(q[1]-.70710678)<1e-6&&Math.Abs(q[3]-.70710678)<1e-6,"rotation");
  var iv=p2.inv[(int)box["liId"]];T((int)iv["size"]==10&&(string)iv["demandGrps"]=="Iron"&&(string)iv["supplyGrps"]=="Cobalt"&&(int)iv["priority"]==5,"container settings");T(((string)iv["woIds"]).Split(',').Select(s=>(string)p2.wo[int.Parse(s)]["gId"]).SequenceEqual(new[]{"DNASequence","Iron"}),"order / source scene item");T(p2.inv[int.Parse((string)box["siIds"])]["woIds"].ToString()=="","secondary inventory");T(p2.objects.Select(i=>p2.wo[i]).Any(o=>(string)o["gId"]=="DNASequence"&&(int)o["trtVal"]==12345&&(int)o["grwth"]==83),"state");T(p2.objects.Select(i=>p2.wo[i]).Any(o=>(string)o["gId"]=="Ball"&&(int)o["set"]==7),"nested item state");
  // Cut/paste: preserve every existing ID, only change selected root transforms and slot label.
  var moved=p.Move(target,1,"Moved");var m=moved.Split('@');
  for(int j=0;j<a.Length;j++)if(j!=3&&j!=8)T(a[j]==m[j],"move unchanged chunk "+j);
  var mp=new Blueprint(moved,55,new Box(new V(98,44,190),new V(103,46,210)));
  T(mp.wo.Count==p.wo.Count&&mp.inv.Count==p.inv.Count,"move does not duplicate or delete records");
  T(mp.objects.SetEquals(p.objects)&&mp.inventories.SetEquals(p.inventories),"move preserves all IDs");
  T(!mp.pos.Where(x=>p.roots.Contains(x.Key)).Any(x=>area.Has(x.Value)),"old base empty");
  T((string)mp.wo[201000001]["pos"]=="101,45,197","moved coordinate");
  T((string)mp.wo[201000001]["rot"]==(string)box["rot"],"moved rotation matches copy");
  T(JToken.DeepEquals(mp.wo[201000001]["liId"],p.wo[201000001]["liId"])&&(int)mp.wo[201000001]["linkedWo"]==201000000,"keep inventory and logical links");
  foreach(int j in p.wo.Keys.Where(k=>!p.roots.Contains(k)))T(JToken.DeepEquals(p.wo[j],mp.wo[j]),"unselected/item row unchanged "+j);
  var mr=mp.wo[201000001].DeepClone();mr["pos"]=p.wo[201000001]["pos"];mr["rot"]=p.wo[201000001]["rot"];T(JToken.DeepEquals(mr,p.wo[201000001]),"all selected metadata except transform unchanged");
  T(a[3].Split('|').Skip(2).SequenceEqual(m[3].Split('|').Skip(2)),"unselected records byte identical");
  T(p.OverlapCount(p.anchor,0,false)==2&&p.OverlapCount(p.anchor,0,true)==0,"move excludes selected roots in overlap test");
  var inplace=p.Move(p.anchor,0,"Same");T(inplace.Split('@')[3]==a[3],"move in place allowed");
  var occupied=src.Replace("\"pos\":\"3,2,3\",\"planet\":77","\"pos\":\"100,45,200\",\"planet\":55");
  var blocked=new Blueprint(occupied,55,area);
  T(blocked.OverlapCount(target,1,true)==1,"move detects outside object");
  Refuses(()=>blocked.Move(target,1,"Blocked"),"move destination occupied");
  var db=p.DestinationBounds(target,1);T(db.Has(V.Transform(p.pos[201000001],p.anchor,target,1)),"rotated footprint contains moved object");
  Refuses(()=>p.Copy(p.anchor,0,"Bad"),"overlap");Refuses(()=>new Blueprint(src.Replace("\"liId\":5","\"liId\":1"),55,area),"player inventory");Refuses(()=>new Blueprint(src.Replace("\"liId\":5","\"liId\":555"),55,area),"missing inventory");Refuses(()=>new Blueprint(src.Replace("\"liId\":5","\"liId\":5,\"liPlanet\":77"),55,area),"remote planet");Refuses(()=>new Blueprint(src.Replace("\"linkedWo\":201000000","\"linkedWo\":201001010"),55,area),"external link");Refuses(()=>new Blueprint(src.Replace("\"liId\":5","\"liId\":5,\"newReference\":45"),55,area),"unknown object schema");Refuses(()=>new Blueprint(src.Replace("\"gId\":\"OtherPlanet\"","\"gId\":\"OtherPlanet\",\"liId\":5"),55,area),"externally shared inventory");Refuses(()=>new Blueprint(src.Replace("201000002,100099999","201000002,7654"),55,area),"missing item");
  // Physically spawned crops are in a grower's secondary inventory, not root position index.
  var garden=src.Replace("\"gId\":\"Container\"","\"gId\":\"VegetableGrower1\"").Replace("\"id\":6,\"woIds\":\"\"","\"id\":6,\"woIds\":\"201000009\"").Replace("\"id\":100099999,\"gId\":\"Iron\"","\"id\":100099999,\"gId\":\"Iron\",\"pos\":\"2,2,2\",\"planet\":55").Replace("{\"id\":101010101","{\"id\":201000009,\"gId\":\"Vegetable0Growable\",\"pos\":\"8,3,4\",\"rot\":\"0,0,0,1\",\"planet\":55,\"grwth\":100}|{\"id\":101010101");
  var gp=new Blueprint(garden,55,area);
  T(gp.dependentPositions.Count==1&&gp.dependentPositions.ContainsKey(201000009),"recognizes physical crop not stored item");
  var gm=gp.Move(target,1,"GardenMoved");
  var gmp=new Blueprint(gm,55,new Box(new V(98,44,190),new V(103,46,210)));
  T((string)gmp.wo[201000009]["pos"]=="101,46,197","move physical crop with parent");
  T((string)gmp.wo[201000009]["rot"]==(string)gmp.wo[201000001]["rot"],"crop yaw moved");
  T((int)gmp.wo[201000009]["grwth"]==100&&gmp.inventories.SetEquals(gp.inventories)&&gmp.objects.SetEquals(gp.objects),"crop move retains growth and IDs");
  T((string)gmp.wo[100099999]["pos"]=="2,2,2","ordinary main-inventory item's stale coordinates preserved");
  var gc=gp.Copy(target,1,"GardenCopied");var gcp=new Blueprint(gc,55,new Box(new V(98,44,190),new V(103,46,210)));
  var newCrop=gcp.wo[gcp.dependentPositions.Keys.Single()];
  T((int)newCrop["id"]!=201000009&&(string)newCrop["pos"]=="101,46,197"&&(int)newCrop["grwth"]==100,"copy physical crop correctly with new ID and original kept");
  T((string)gcp.wo[201000009]["pos"]=="8,3,4"&&gcp.wo.Count==gp.wo.Count+gp.objects.Count,"original crop and count preserved");
  string tmp=Path.Combine(Path.GetTempPath(),"basecopy-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(tmp);try{string path=Path.Combine(tmp,"New.json");Blueprint.StoreNewSlot(path,r);T(File.ReadAllText(path)==r,"published file");Refuses(()=>Blueprint.StoreNewSlot(path,"bad"),"no overwrite");T(File.ReadAllText(path)==r&&Directory.GetFiles(tmp).Length==1,"original / temp intact");}finally{Directory.Delete(tmp,true);}
  // Large world fixture: preserve counts on a thousands-of-buildings copy and parse the resulting slot again.
  var olist=new List<JObject>();var ilist=new List<JObject>();for(int j=0;j<5000;j++){int id=202000000+j*2;int iid=100+j;olist.Add(O("{'id':"+id+",'gId':'Cabinet','planet':55,'pos':'"+(j%100)+",3,"+(j/100)+"','liId':"+iid+"}"));olist.Add(O("{'id':"+(id+1)+",'gId':'Iron'}"));ilist.Add(O("{'id':"+iid+",'woIds':'"+(id+1)+"','size':20}"));}
  var large=Fixture().Split('@');large[3]=Rows(olist.ToArray());large[4]=Rows(ilist.ToArray());var clock=System.Diagnostics.Stopwatch.StartNew();var bp=new Blueprint(string.Join("@",large),55,new Box(new V(-1,0,-1),new V(101,6,51)));var lc=bp.Copy(new V(1000,90,1000),2,"Large");var check=new Blueprint(lc,55,new Box(new V(940,88,969),new V(1060,92,1031)));T(check.roots.Count==5000&&check.inventories.Count==5000&&check.objects.Count==10000,"5k-cabinet scale round-trip");Console.WriteLine("5,000 full cabinets: "+clock.ElapsedMilliseconds+" ms (parse/copy/reparse).");
  clock.Restart();var lm=bp.Move(new V(1000,90,1000),2,"LargeMoved");var movedLarge=new Blueprint(lm,55,new Box(new V(940,88,969),new V(1060,92,1031)));T(movedLarge.roots.Count==5000&&movedLarge.objects.SetEquals(bp.objects)&&movedLarge.inventories.SetEquals(bp.inventories)&&movedLarge.inv.Count==bp.inv.Count&&movedLarge.wo.Count==bp.wo.Count,"5k-cabinet move round-trip without duplicate records");Console.WriteLine("5,000 full cabinets: "+clock.ElapsedMilliseconds+" ms (move/reparse).");
  Console.WriteLine("PASS: "+n+" checks (originals, nested inventories, links, metadata, rotation, atomic output, fail-closed paths).");
 }
}}
