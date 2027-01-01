using System.Collections.Generic;
using System.Linq;
using System;
using System.IO;
class Checks {
 static void Assert(bool x,[System.Runtime.CompilerServices.CallerLineNumber]int line=0){if(!x)throw new Exception("Falha na linha "+line+", verificação "+n);n++;}
 static int n;
 static void ReleaseTests(){
  Assert(Health.Level(0)=="Saudável"&&Health.Level(2)=="Falha"&&Health.Level(5)=="Indisponível");
  Assert(GpuProbe.Peak(new[]{"pid_1_luid_a_phys_0_eng_2_engtype_3D","pid_2_luid_a_phys_0_eng_2_engtype_3D","pid_3_luid_a_phys_0_eng_1_engtype_3D"},new[]{35.0,50.0,22.0})==85);
  Assert(GpuProbe.Peak(new string[0],new double[0])==-1);
 }
 static bool Refuses(Action act){try{act();return false;}catch(InvalidDataException){return true;}}
 // O mesmo programa em PCs diferentes: cada um recebe só o que combina com ele.
 static void Hardware27(){
  var keep=Pc.Now;
  try{
   Func<Pc,string[]> picks=p=>{Pc.Now=p;return Ry.All.Where(x=>x.Rec).Select(x=>x.Tag).ToArray();};
   var desk=picks(new Pc{CpuMaker="GenuineIntel",Sticks=2});var note=picks(new Pc{CpuMaker="AuthenticAMD",Laptop=true,Sticks=2});
   Assert(desk.Contains("PowerThrottling")&&desk.Contains("UsbPowerSaving")&&!note.Contains("PowerThrottling")&&!note.Contains("UsbPowerSaving")&&desk.Length>note.Length);
   foreach(string t in new[]{"HPET","DynamicTick","Congestion","LargeSystemCache"})Assert(Ry.Find(t).Retired&&!desk.Contains(t)&&Ry.Find(t).Off.Count>0);
   Pc.Now=new Pc();Assert(Ry.Find("SysMain").Why==null&&Ry.Find("VBS").Why==null&&Ry.Find("Hibernation").Why==null);
   Pc.Now=new Pc{HardDisk=true,Riot=true,Laptop=true,Touch=true};Assert(Ry.Find("SysMain").Why!=null&&Pc.Now.Locked("VBS").Contains("Riot")&&Ry.Find("Hibernation").Why!=null&&Ry.Find("WindowsInk").Why!=null);
   Pc.Now=new Pc{Faceit=true};Assert(Pc.Now.Locked("VBS").Contains("FACEIT")&&Pc.Now.Locked("SysMain")==null);
   Assert(Ry.Find("VBS").On.All(o=>!string.Join(" ",o.A).Contains("RunAsPPL"))&&Ry.Find("GameBar").On.All(o=>!string.Join(" ",o.A).Contains("OverlayTestMode"))&&Ry.Find("Mpo").On.Count==1);
   var slow=new Pc{CpuMaker="GenuineIntel",Ram=15.8,Sticks=1,RamNow=2133,RamRated=3200,Panels=new[]{new Pc.Panel{Name="X",Width=1920,Height=1080,Now=60,Best=165}}}.Tips();
   Assert(slow.Count(x=>x.Mark==Pc.Mark.Look)==3&&slow.Any(x=>x.Title.Contains("60 Hz")&&x.FixName.Contains("165")&&x.Fix!=null)&&slow.Any(x=>x.Text.Contains("XMP")&&!x.Text.Contains("EXPO")));
   var good=new Pc{CpuMaker="AuthenticAMD",Ram=31.9,Sticks=2,RamNow=6000,RamRated=6000,Panels=new[]{new Pc.Panel{Name="X",Now=144,Best=144}}}.Tips();Assert(good.Length==2&&good.All(x=>x.Mark==Pc.Mark.Ok&&x.Fix==null));
   Assert(new Pc{Ram=15.5,Sticks=1,Soldered=true}.Tips().All(x=>x.Mark==Pc.Mark.Ok)&&new Pc().Tips().Length==0);
   Assert(new Pc().Gates().All(x=>x.Mark==Pc.Mark.Unknown)&&new Pc{CpuMaker="AuthenticAMD",Tpm2=false,Iommu=false}.Gates().Count(x=>x.Text.Contains("fTPM")||x.Text.Contains("procure IOMMU"))==2&&new Pc{CpuMaker="GenuineIntel",Iommu=false}.Gates()[2].Text.Contains("VT-d"));
  }finally{Pc.Now=keep;}
  var real=Pc.Read();Console.WriteLine("2.7 • hardware OK   ·   notebook "+real.Laptop+", HD "+real.HardDisk+", memória "+real.Sticks+"x "+real.RamNow+"/"+real.RamRated+", monitores "+string.Join(" ",real.Panels.Select(x=>x.Now+"/"+x.Best))+", TPM2 "+real.Tpm2+", SB "+real.SecureBoot+", VBS "+real.Vbs+", HVCI "+real.Hvci+", IOMMU "+real.Iommu+", Riot "+real.Riot+", FACEIT "+real.Faceit);
 }
 static void News27(){
  var v=News.Parse("# Novidades\r\n\r\n## 2.6.0\r\n\r\n- **Um.** dois `x`\r\n## 2.10.0\n- **Tela**, em Hardware: avisa algo.\n- **Pronto:** mostra.\n- sem título\n## lixo\n- **perdido.**\n## 2.5.0\n");
  Assert(v.Length==2&&v[0].Number==new Version(2,10,0)&&v[1].Number==new Version(2,6,0)&&v[1].Notes[0].Title=="Um"&&v[1].Notes[0].Text=="Dois x");
  Assert(v[0].Notes[0].Title=="Tela, em Hardware"&&v[0].Notes[0].Text=="Avisa algo."&&v[0].Notes[1].Title=="Pronto"&&v[0].Notes[1].Text=="Mostra."&&v[0].Notes[2].Title==""&&v[0].Notes[2].Text=="Sem título");
  Assert(News.Parse(null).Length==0&&News.All.Length>1&&News.All[0].Number==Updater.Current&&News.All.All(x=>x.Notes.All(n=>!(n.Title+n.Text).Contains("*"))));
  var a=new Version(2,6,0);var b=new Version(2,7,0);Assert(News.Due(a,b,true)&&News.Due(a,b,false)&&!News.Due(b,b,true)&&!News.Due(b,a,true)&&News.Due(null,b,true)&&!News.Due(null,b,false));
  Console.WriteLine("2.7 • novidades OK");
 }
 static void Update26(){
  string hash=new string('a',64),url="https://github.com/"+Updater.Repo+"/releases/download/v9.1.0/Vertice.exe";
  Func<string,string,string,string,string> feed=(tag,name,digest,link)=>"{\"url\":\"x\",\"tag_name\":\""+tag+"\",\"name\":\"Vértice 9.1.0\",\"assets\":[{\"url\":\"y\",\"name\":\""+name+"\",\"uploader\":{\"login\":\"z\",\"id\":7},\"size\":3000000,\"digest\":"+digest+",\"browser_download_url\":\""+link+"\"}],\"body\":\"texto \\\"tag_name\\\":\\\"v99.0.0\\\"\"}";
  string good="\"sha256:"+hash+"\"";var r=Updater.Parse(feed("v9.1.0","Vertice.exe",good,url));
  Assert(r.Number==new Version(9,1,0)&&r.Number>Updater.Current&&r.Url==url&&r.Size==3000000&&r.Hash==hash.ToUpperInvariant());
  foreach(var bad in new[]{feed("9.1","Vertice.exe",good,url),feed("v9.1.0","Outro.exe",good,url),feed("v9.1.0","Vertice.exe","null",url),feed("v9.1.0","Vertice.exe",good,"https://github.com/outro/Vertice/releases/download/v9.1.0/Vertice.exe"),"{}","<html>"})Assert(Refuses(()=>Updater.Parse(bad)));
  foreach(string ok in new[]{url,"https://release-assets.githubusercontent.com/a?b=c"})Assert(Updater.Trusted(new Uri(ok)));
  foreach(string no in new[]{"http://github.com/"+Updater.Repo+"/releases/download/v1/x","https://github.com/outro/x/releases/download/v1/x","https://github.com.evil.invalid/"+Updater.Repo+"/releases/download/v1/x","https://githubusercontent.com.evil.invalid/x","https://a@github.com/"+Updater.Repo+"/releases/download/v1/x"})Assert(!Updater.Trusted(new Uri(no)));
  string dir=Path.Combine(Path.GetTempPath(),"vertice-teste-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
  try{
   string self=Path.Combine(dir,"v.exe"),next=self+".novo";File.WriteAllText(self,"antigo");File.WriteAllText(next,"novo");
   string real;using(var sha=System.Security.Cryptography.SHA256.Create())real=BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(next))).Replace("-","");
   Updater.Verify(next,new Updater.Release{Hash=real,Size=4});Assert(Refuses(()=>Updater.Verify(next,new Updater.Release{Hash=real,Size=5}))&&Refuses(()=>Updater.Verify(next,new Updater.Release{Hash=hash,Size=4})));
   Updater.Swap(next,self);Assert(File.ReadAllText(self)=="novo"&&File.ReadAllText(self+".anterior")=="antigo"&&!File.Exists(next));
   Updater.Undo(self);Assert(File.ReadAllText(self)=="antigo"&&!File.Exists(self+".anterior"));
   bool failed=false;try{Updater.Swap(next,self);}catch(IOException){failed=true;}Assert(failed&&File.ReadAllText(self)=="antigo");
  }finally{Directory.Delete(dir,true);}
  Console.WriteLine("2.6 • atualização OK");
 }
 static void Version25(){
  // internet: as mesmas contas do pacote da Cloudflare
  Func<double,double,bool> near=(a,b)=>Math.Abs(a-b)<.0001;
  Assert(SpeedRun.Percentile(new double[0],.5)==-1&&SpeedRun.Percentile(new double[]{7},.9)==7&&near(SpeedRun.Percentile(new double[]{4,1,3,2},.5),2.5)&&near(SpeedRun.Percentile(Enumerable.Range(1,11).Select(x=>(double)x),.9),10));
  Assert(SpeedRun.JitterOf(new double[]{10})==-1&&near(SpeedRun.JitterOf(new double[]{10,14,12}),3));
  Assert(SpeedRun.Scores(500,500,5,2,8,9,0).SequenceEqual(new[]{4,4,4}));Assert(SpeedRun.Scores(.5,.5,600,600,2000,2000,60).SequenceEqual(new[]{0,0,0}));
  Assert(SpeedRun.Scores(40,10,30,8,45,60,0).SequenceEqual(new[]{2,2,3}));Assert(SpeedRun.Scores(100,20,-1,-1,-1,-1,-1).SequenceEqual(new[]{-1,-1,-1}));
  Assert(SpeedRun.Plan.Where(x=>x.Kind=='D').Sum(x=>x.Bytes*x.Count)==969000000&&SpeedRun.Plan.Where(x=>x.Kind=='U').Sum(x=>x.Bytes*x.Count)==296800000);
  Assert(near(Link.ServerTime("cfRequestDuration;dur=12.5"),12.5)&&near(Link.ServerTime("cfSpeedA;dur=1, cfSpeedB;dur=2"),3)&&Link.ServerTime(null)==0);
  Assert(near(Link.ServerTime("cfRequestDuration;dur=52.5, cfL4;desc=\"?proto=TCP&rtt=8600\""),52.5));Assert(near(SpeedRun.Refine(0,64,50,9),3.75)&&SpeedRun.Refine(2,64,0,9)==2&&SpeedRun.Refine(2,200,50,9)==2&&SpeedRun.Refine(2,64,50,-1)==2);
  const string meta="{\"clientIp\":\"1.2.3.4\",\"asn\":28573,\"asOrganization\":\"Claro \\u00e9\",\"city\":\"X\"}";Assert(SpeedRun.Field(meta,"asn")=="28573"&&SpeedRun.Field(meta,"asOrganization")=="Claro é"&&SpeedRun.Field(meta,"nada")==""&&SpeedRun.Field(null,"a")=="");
  var past=new SpeedRun.Past{When=new DateTime(2027,1,1,10,20,30),Down=487.25,Up=-1,Latency=9.5,Jitter=1,Loss=0,City="São|Paulo"};var back=SpeedRun.Decode(SpeedRun.Encode(past));Assert(back.When==past.When&&back.Down==487.25&&back.Up==-1&&back.City=="SãoPaulo");
  foreach(var bad in new[]{null,"","VTV1|x|1|1|1|1|1|a","VTV2|2027-01-01T00:00:00|1|1|1|1|1|a","VTV1|2027-01-01T00:00:00|a|1|1|1|1|a"})Assert(SpeedRun.Decode(bad)==null);
  Assert(SpeedRun.Explain(new Link.Refused(429,1)).Contains("429")&&SpeedRun.Explain(new AggregateException(new System.Net.Sockets.SocketException(11001))).Contains("DNS")&&SpeedRun.Explain(new System.Net.Sockets.SocketException(10051)).Contains("rota"));
  SpeedLoop();
  // DNS
  var q=DnsRace.Query(0x1234,"a.bc");Assert(q.Length==12+6+4&&q[0]==0x12&&q[12]==1&&q[14]==2);
  Assert(DnsRace.Answers(new byte[]{1,2,0x81,0x80,0,1,0,1,0,0,0,0},0x102)&&!DnsRace.Answers(new byte[]{1,2,0x81,0x83,0,1,0,0,0,0,0,0},0x102)&&!DnsRace.Answers(new byte[]{9,2,0x81,0x80,0,1,0,1,0,0,0,0},0x102)&&!DnsRace.Answers(new byte[3],0));
  Assert(NetChange.Names.Length==NetChange.Servers.Length);
  // estabilidade
  Func<int,int,List<int>> L=(ms,n)=>Enumerable.Repeat(ms,n).ToList();var drop=L(20,30);drop[4]=-1;var wifi=L(2,30);wifi[3]=-1;
  Assert(PingWatch.Verdict(L(1,3),L(20,3))==0&&PingWatch.Verdict(L(1,30),L(20,30))==1&&PingWatch.Verdict(wifi,L(20,30))==2&&PingWatch.Verdict(L(1,30),drop)==3&&PingWatch.Verdict(L(1,30),L(-1,30))==4&&PingWatch.Verdict(new List<int>(),L(20,30))==1);
  Assert(PingWatch.Loss(L(-2,5))==-1&&PingWatch.Loss(drop)>3);
  // sensores: decodificação conferida com o k10temp do Linux
  Assert(CpuSense.Ryzen(54u*8<<21,"AMD Ryzen 5 5600GT")==54&&CpuSense.Ryzen((54u+49)*8<<21|0x80000,"AMD Ryzen 5 5600GT")==54&&CpuSense.Ryzen((54u+49)*8<<21|0x30000,"")==54&&CpuSense.Ryzen(74u*8<<21,"AMD Ryzen 7 2700X")==64&&CpuSense.Ryzen(0,"")==-1);
  Assert(CpuSense.Core(0x80000000L|45<<16,100)==55&&CpuSense.Core(45<<16,100)==-1);
  using(var h=System.Security.Cryptography.SHA256.Create()){var names=new[]{"Amd","Intel"};foreach(var n in names){var f=typeof(CpuSense).GetField(n,System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);var b=CpuSense.Unpack((string)f.GetRawConstantValue());Assert(BitConverter.ToString(h.ComputeHash(b)).Replace("-","")==(n=="Amd"?"DAE74615761B78BDF064DFB3E136252DDCC6FC727D88F14738D0E5800D427A91":"D6ED85D65AB17A22F813EF98207D6D537155EE2DED5976A21CB48413C9B92E5F"));}}
  Assert(GpuSense.Celsius(0)==-1&&GpuSense.Celsius(61)==61&&GpuSense.Celsius(54000)==-1);var log=new int[1+512];log[1+16]=1;log[2+16]=63;Assert(GpuSense.Pick(log,8)==63&&GpuSense.Pick(log,9)==-1&&GpuSense.Pick(null,1)==-1);
  var order=new[]{"AMD Radeon(TM) Graphics","NVIDIA GeForce GTX 1660","Radeon RX 580 Series","Intel(R) UHD Graphics 630"}.OrderBy(SystemData.GpuRank).ToArray();Assert(order[0]=="NVIDIA GeForce GTX 1660"&&order[1]=="Radeon RX 580 Series"&&SystemData.GpuRank("AMD Radeon(TM) RX Vega 11 Graphics")==2);
  // ligar e desligar na conta, com cópia, sem cópia e com cópia velha
  int now=1,keep=-3,stored=0;var e=new Engine(i=>now,(i,v)=>now=v,i=>keep,(i,v)=>keep=v,i=>{keep=-3;stored++;});int id=Array.FindIndex(Engine.Items,x=>x.Name=="EnableTransparency");
  Assert(e.TurnOn(id)&&now==0&&keep==1&&e.TurnOn(id)&&e.TurnOff(id)&&now==1&&keep==-3&&stored==1);now=-1;keep=1;Assert(e.TurnOn(id)&&now==0&&keep==-1&&stored==2&&e.TurnOff(id)&&now==-1);now=0;keep=-3;Assert(e.TurnOff(id)&&now==-1);
  Assert(Ry.Touches(@"Control Panel\Mouse","MouseSpeed")&&!Ry.Touches(@"Software\Nada","X"));
  // Textos próprios: completos, sem repetição e sempre com grupo conhecido.
  Assert(Ry.All.Length==127&&Ry.All.All(x=>x.Title.Length>2&&x.Title.Length<46&&x.Note.Length>15&&x.Group!="")&&Ry.All.Select(x=>x.Title).Distinct().Count()==127);
  Assert(Ry.Policies.Length==187&&Ry.Policies.All(x=>x.Title!=""&&x.Group!="")&&Ry.Policies.Select(x=>x.Group+x.Title).Distinct().Count()==187);
  // Chaves que só o administrador lê não podem deixar um ajuste aplicado como incompleto.
  var tele=Ry.Find("TelemetryServices");var look=Ry.Look;
  try{
   Func<Ry.Spot,object> wanted=p=>{foreach(var o in tele.On)if(o.K=='S'&&p.Path.EndsWith(o.A[1],StringComparison.OrdinalIgnoreCase)&&p.Name==o.A[2])return int.Parse(o.A[4]);return null;};
   Func<Ry.Spot,bool> guarded=p=>p.Path.IndexOf("autologger",StringComparison.OrdinalIgnoreCase)>=0;
   var only=new Ry.Item{Tag="TesteLeitura"};only.On.AddRange(tele.On.Where(o=>o.K=='S'));
   Ry.Look=wanted;var all=Ry.Read(only,Ry.Sid);Assert(all.Full&&all.Locked==0&&all.Missing==null);
   Ry.Look=p=>{if(guarded(p))throw new System.Security.SecurityException();return wanted(p);};var shut=Ry.Read(only,Ry.Sid);Assert(shut.Full&&shut.Locked==3&&shut.Total==all.Total-3);
   Ry.Look=p=>guarded(p)?1:wanted(p);var differ=Ry.Read(only,Ry.Sid);Assert(differ.Part&&!differ.Full&&differ.Good==all.Total-3&&differ.Missing.Contains("Diagtrack-Listener"));
   Ry.Look=p=>{throw new System.Security.SecurityException();};Assert(!Ry.Read(only,Ry.Sid).Absent);
  }finally{Ry.Look=look;}
  Update26();Hardware27();News27();
  Console.WriteLine("2.5 • internet, DNS, estabilidade, sensores e chaves OK");
 }
 // Servidor local mínimo: confere o motor inteiro, com limite de pedidos e arquivo recusado, sem usar a internet.
 static void SpeedLoop(){
  var server=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0);server.Start();int port=((System.Net.IPEndPoint)server.LocalEndpoint).Port,limited=0;
  var loop=new System.Threading.Thread(()=>{try{for(;;){var c=server.AcceptTcpClient();new System.Threading.Thread(()=>{try{using(c)using(var s=c.GetStream()){c.NoDelay=true;var r=new StreamReader(s,System.Text.Encoding.ASCII);byte[] body=new byte[65536];
   for(;;){var first=r.ReadLine();if(first==null)return;int length=0;string h;while((h=r.ReadLine())!="")if(h.StartsWith("Content-Length:"))length=int.Parse(h.Substring(15));
    Action<string> send=t=>{var b=System.Text.Encoding.ASCII.GetBytes(t);s.Write(b,0,b.Length);};
    if(first.StartsWith("POST")){var junk=new char[4096];while(length>0)length-=r.Read(junk,0,Math.Min(junk.Length,length));System.Threading.Thread.Sleep(25);send("HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n");continue;}
    if(first.Contains("/meta")){Func<string,string> part=t=>t.Length.ToString("x")+"\r\n"+t+"\r\n";send("HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\n"+part("{\"clientIp\":\"1.2.3.4\",\"colo\":{\"iata\":\"POA\",\"c")+part("ity\":\"Porto Alegre\"}}")+"0\r\n\r\n");continue;}
    int n=int.Parse(first.Split('=')[1].Split(' ')[0]);if(n==200000&&System.Threading.Interlocked.Increment(ref limited)==1){send("HTTP/1.1 429 X\r\nRetry-After: 1\r\nContent-Length: 0\r\n\r\n");continue;}
    if(n>300000){send("HTTP/1.1 403 X\r\nContent-Length: 0\r\n\r\n");continue;}
    send("HTTP/1.1 200 OK\r\nServer-Timing: cfRequestDuration;dur=0.1\r\nServer-Timing: cfL4;desc=\"?proto=TCP&rtt=9\"\r\nContent-Length: "+n+"\r\n\r\n");for(int left=n;left>0;){int k=Math.Min(left,body.Length);s.Write(body,0,k);left-=k;if(n>0)System.Threading.Thread.Sleep(5);}}}}catch{}}){IsBackground=true}.Start();}}catch{}}){IsBackground=true};loop.Start();
  var steps=new[]{new SpeedRun.Step('L',0,6),new SpeedRun.Step('D',200000,3),new SpeedRun.Step('U',200000,2),new SpeedRun.Step('D',400000,2)};
  var run=new SpeedRun(new Uri("http://127.0.0.1:"+port),steps,false);run.Run();server.Stop();
  Assert(run.Done&&run.Problem==""&&run.Phase=="Concluído");
  Assert(run.Raw.Contains("cfRequestDuration")&&run.Raw.Contains("cfL4"));
  Assert(run.Down>0&&run.Up>0&&run.Latency>=0&&run.Jitter>=0&&limited>=2);
  Assert(run.Note.Contains("403")&&run.City=="Porto Alegre"&&run.Colo=="POA"&&run.Ip=="1.2.3.4"&&run.Family=="IPv4");
  Assert(run.MovedDown==600000&&run.MovedUp==400000);
  var closed=new SpeedRun(new Uri("http://127.0.0.1:"+port),steps,false);closed.Run();Assert(closed.Problem!=""&&closed.Down<0);
 }


#if FINAL
 static void ReadyTests(){
  var list=Enumerable.Range(0,4).SelectMany(i=>InstallGuide.Group(i)).ToArray();
  Assert(list.Length==33&&list.Distinct().Count()==33&&list.All(p=>p.Wing));
  Assert(!InstallGuide.Group(-1).Any()&&!InstallGuide.Group(77).Any());
  Assert(InstallGuide.Group(0).Any(p=>p.Key=="Valve.Steam"));
  Assert(InstallGuide.Group(2).Any(p=>p.Key=="CXWorld.CapFrameX"));
  var missing=InstallGuide.Pick(0,new[]{"Steam","Brave","Discord"});
  Assert(!missing.Any(p=>p.Key=="Valve.Steam"||p.Key=="Discord.Discord"));
  Assert(!InstallGuide.Pick(0,null).Any());
  var vc=Setup.All.First(p=>p.Local);
  Assert(InstallGuide.Check(list,"",p=>false).Length==1);
  Assert(InstallGuide.Check(list,"ok",p=>false).Length==0);
  Assert(InstallGuide.Check(new[]{vc},"",p=>false).Length==1);
  Assert(InstallGuide.Check(new[]{vc},"",p=>true).Length==0);
  Assert(InstallGuide.Check(new[]{Setup.All.First(x=>x.Web)},"ok",p=>true).Length==1);
  var plan=Plan.Create(list.Concat(new[]{vc}));
  Assert(Plan.Decode(plan.Encode()).Jobs.Count==list.Length+1);
  Console.WriteLine("Perfis de instalação, seleção, verificação e fila OK");
 }
#endif
 static void CareTests(){
  Assert(ServiceCare.List.Length==5);
  foreach(var id in new[]{"WinDefend","wuauserv","Spooler ","spooler","Spooler & echo","",null,"XblAuthManager","Dhcp","EventLog"}){
   bool bad=false;try{ServiceCare.Args(id,3);}catch(InvalidDataException){bad=true;}Assert(bad);
  }
  var folder=Path.Combine(Engine.Folder,"care");Directory.CreateDirectory(folder);
  var store=new LocalCare(folder);
  foreach(var item in ServiceCare.List){
   string key=item.Id;
   foreach(int prior in new[]{2,12}){
    int state=prior,writes=0;
    var flow=new ServiceCare(store,id=>state,(id,value)=>{Assert(store.ReadService(id)==prior);writes++;state=value;return true;});
    Assert(ServiceCare.Args(key,prior)=="config "+key+" start= "+(prior==2?"auto":"delayed-auto"));
    Assert(flow.Change(key,prior,false)&&state==3&&writes==1);
    Assert(!flow.Change(key,prior,false)&&writes==1);
    state=4;Assert(!flow.Change(key,prior,true)&&writes==1);state=3;
    Assert(flow.Change(key,prior,true)&&state==prior&&writes==2&&store.ReadService(key)==-1);
    Assert(!flow.Change(key,prior,true));
    var cancel=new ServiceCare(store,id=>prior,(id,v)=>false);
    Assert(!cancel.Change(key,prior,false)&&store.ReadService(key)==-1);
    int reads=0;
    var stale=new ServiceCare(store,id=>++reads==1?prior:4,(id,v)=>throw new Exception("unexpected write"));
    Assert(!stale.Change(key,prior,false)&&store.ReadService(key)==prior);
    Assert(!stale.Clear(key,prior));Assert(cancel.Clear(key,prior));
   }
   foreach(int unsupported in new[]{0,1,4,5,7,10,55}){
    bool invalid=false;try{ServiceCare.Args(key,unsupported);}catch(InvalidDataException){invalid=true;}Assert(invalid);
   }
  }
  string damaged=Path.Combine(folder,"svc-Spooler.txt");
  File.WriteAllText(damaged,"VTX|Spooler|9999");
  Assert(store.ReadService("Spooler")==-2);
  var blocked=new ServiceCare(store,id=>2,(id,v)=>true);
  Assert(!blocked.Change("Spooler",2,false));
  File.Delete(damaged);
  Assert(CleanCatalog.Apps.Length>=12);
  Assert(CleanCatalog.Apps.Select(x=>x.Family).Distinct().Count()==CleanCatalog.Apps.Length);
  foreach(var app in CleanCatalog.Apps){
   if(app.Protected){Assert(!store.Remember(app.Family));continue;}
   Assert(store.Remember(app.Family)&&store.Listed(app.Family));
   Assert(store.Remember(app.Family));
   Assert(app.StoreUri.StartsWith("ms-windows-store://pdp/?ProductId="));
  }
  Assert(!store.Remember("..\\test")&&!store.Remember("Microsoft.WindowsStore_8wekyb3d8bbwe"));
  Assert(CleanCatalog.Tips.All(i=>Engine.Items[i].Section=="Privacidade"));
  Assert(Engine.Items[33].Valid(2)&&!Engine.Items[33].Valid(0)&&!Engine.Items[33].Valid(5));
  Assert(!Engine.Items[34].Valid(0)&&Engine.Items[34].Valid(2));
  foreach(string file in Directory.GetFiles(folder))File.Delete(file);Directory.Delete(folder);
  Console.WriteLine("Serviços, consentimento, cópias e catálogo verificados em simulação");
 }
 static void BackupTests(){
  var kit=new Transfer();
  kit.Apps.Add(Setup.Find("Brave.Brave"));kit.Apps.Add(Setup.All.First(p=>p.Local));
  kit.Options.Add(6);kit.Options.Add(3);
  var text=kit.Encode();var copy=Transfer.Decode(text);
  Assert(copy.Apps.SetEquals(kit.Apps)&&copy.Options.SetEquals(kit.Options));
  Assert(!text.Contains("Usuario")&&!text.Contains("csv")&&!text.Contains("http"));
  foreach(string invalid in new[]{"",text+"\nA|Brave.Brave",text+"\nA|Brave.Brave --force",text+"\nX|..",text+"\nA|"+Setup.All.First(p=>p.Web).Key,text+"\nT|NotAKey",text.Replace("Brave.Brave","C:\\temp\\evil.exe"),new string('A',33000)}) {
   bool refused=false;try{Transfer.Decode(invalid);}catch(InvalidDataException){refused=true;}Assert(refused);
  }
  Assert(Engine.Items.Take(27).Last().Name=="RotatingLockScreenOverlayEnabled");
  Assert(Engine.Items.Skip(27).All(a=>a.Level==2));
  var root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"SaveTest-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(root);
  Assert(GameScan.Parse(@"{""games"":{},""overall"":{""processedGames"":0,""totalGames"":0,""processedBytes"":0}}").Titles.Length==0);
  Assert(new GameScan{Titles=new[]{"QA"},Bytes=11}.Summary.EndsWith("11 B"));
  foreach(var raw in new[]{@"{""errors"":{}}",@"{""games"":{},""overall"":{""processedGames"":0,""totalGames"":1,""processedBytes"":0}}",@"{""games"":{},""overall"":{""processedGames"":0,""totalGames"":0,""processedBytes"":-1}}"}){
   bool block=false;try{GameScan.Parse(raw);}catch(InvalidDataException){block=true;}Assert(block);
  }
  bool badPackage=false;try{Saves.Stage(new byte[]{0,1,2},root);}catch(InvalidDataException){badPackage=true;}Assert(badPackage);
  bool exists=false;try{Saves.Create("x","x",root,new GameScan{Titles=new[]{"QA"}});}catch(InvalidDataException){exists=true;}Assert(exists);
  var whole=new Transfer();whole.Apps.UnionWith(Setup.All.Where(a=>!a.Web));whole.Options.UnionWith(Enumerable.Range(0,Engine.Items.Length));
  Assert(whole.Encode()==Transfer.Decode(whole.Encode()).Encode());
  string f=Path.Combine(root,"Vértice teste.vtxpc");
  Transfer.SaveNew(f,text);Assert(Transfer.Read(f).Options.SetEquals(kit.Options));
  bool duplicate=false;try{Transfer.SaveNew(f,text);}catch(IOException){duplicate=true;}Assert(duplicate);
  Assert(!Saves.Verified(f));
  string game=Path.Combine(root,"ficticio.sav");File.WriteAllText(game,"slot1");Saves.Seal(root);Assert(Saves.Validate(root));
  File.WriteAllText(game,"slot2");Assert(!Saves.Validate(root));File.WriteAllText(game,"slot1");Assert(Saves.Validate(root));
  File.Delete(game);Assert(!Saves.Validate(root));
  File.Delete(f);File.Delete(Path.Combine(root,Saves.Receipt));Directory.Delete(root);
  Assert(Saves.Quote("C:\\Uma pasta\\Game")=="\"C:\\Uma pasta\\Game\"");
  bool unsafeArg=false;try{Saves.Quote("C:\\p\" --force");}catch(InvalidDataException){unsafeArg=true;}Assert(unsafeArg);
  Assert(BraveBridge.Address(true)=="brave://password-manager/settings"&&BraveBridge.Address(false)=="brave://bookmarks/");
  Console.WriteLine("Perfil portátil, integridade, segurança de entrada e Brave OK");
 }

 static void QueueTests(){
  Assert(Setup.All.Length==Build.Catalog);
  Assert(Setup.All.Count(x=>x.Web)==Build.Web&&Setup.All.Count(x=>x.Wing)==Build.Wing&&Setup.All.Count(x=>x.Local)==12);
  Assert(Setup.All.Select(x=>x.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count()==Build.Catalog);
  var apps=Setup.All.Where(x=>x.Wing).ToArray();
  foreach(var a in apps){Assert(a.Args.Contains("--no-upgrade")&&a.Args.Contains("--source winget")&&a.Args.Contains("--exact --id "+a.Key+" ")&&!a.Args.Contains("--force"));Assert(!a.Args.Contains("ignore-security"));}
  var runtimes=Setup.All.Where(x=>x.Local).ToArray();
  foreach(var a in runtimes)Assert(a.Hash.Length==64&&!a.Key.Contains("\\")&&!a.Args.Contains("&"));
  Assert(Setup.Find("../winget.exe")==null&&Setup.Find("Brave.Brave & calc")==null);
  Assert(Setup.Outcome(0)==InstallState.Installed);
  Assert(Setup.Outcome(3010)==InstallState.Restart);
  Assert(Setup.Outcome(unchecked((int)0x8A150061))==InstallState.Present);
  Assert(Setup.Outcome(unchecked((int)0x8A15010A))==InstallState.Blocked);
  Assert(Setup.Outcome(1603)==InstallState.Failed);
  Assert(Setup.Outcome(1638)==InstallState.Failed);
  Assert(Setup.Outcome(1223)==InstallState.Cancelled);
  Assert(Setup.Percent("   32% ")==32&&Setup.Percent("300%")==-1&&Setup.Percent("9.0 MB / 12.0 MB")==75&&Setup.Percent("ver 1.0")==-1);

  foreach(string arch in new[]{"x86","x64"}){
   var vc=Setup.Find("vcredist_v14."+arch+".exe");
   string title="Microsoft Visual C++ v14 Redistributable ("+arch+")";
   Assert(Setup.Covers(vc,title,"14.51.36247.0"));
   Assert(!Setup.Covers(vc,title,"14.40.12345.0"));
   Assert(!Setup.Covers(vc,title.Replace(arch,arch=="x86"?"x64":"x86"),"14.51.36247.0"));
   Assert(Setup.Covers(Setup.Find("vcredist2013_"+arch+".exe"),title.Replace("v14","2013"),"12.0.40664.0"));
   Assert(!Setup.Covers(Setup.Find("vcredist2013_"+arch+".exe"),title.Replace("v14","2013"),"12.0.30501.0"));
   Assert(Setup.Covers(Setup.Find("vcredist2012_"+arch+".exe"),title.Replace("v14","2012"),"11.0.61030.0"));
  }
  var q=Plan.Create(new[]{apps[0],runtimes[0],apps[1],apps[0]});
  Assert(q.Jobs.Count==3&&q.Jobs.First().Item.Local);
  var reports=new List<string>();int calls=0;
  q.Run(job=>{calls++;return calls==1?0:calls==2?1603:3010;},()=>false,()=>reports.Add(q.Encode()));
  Assert(calls==3&&q.Done==1&&q.Jobs[1].State==InstallState.Failed&&q.Jobs[2].State==InstallState.Restart);
  var interrupted=Plan.Decode(reports[0]);Assert(interrupted.Jobs[0].State==InstallState.Interrupted&&interrupted.Done==0);
  var second=Plan.Decode(q.Encode());calls=0;
  second.Run(job=>{calls++;return 0;},()=>false,()=>{});
  Assert(calls==2&&second.Done==3);
  var paused=Plan.Create(apps);calls=0;
  paused.Run(job=>{calls++;return 0;},()=>calls>=1,()=>{});Assert(calls==1&&paused.Done==1);
  var blocked=Plan.Create(apps);
  blocked.Run(job=>1223,()=>false,()=>{});Assert(blocked.Jobs[0].State==InstallState.Cancelled&&blocked.Jobs[1].State==InstallState.Pending);
  bool fail=false;calls=0;
  try{Plan.Create(apps).Run(j=>{calls++;return 0;},()=>false,()=>{throw new IOException();});}catch(IOException){fail=true;}
  Assert(fail&&calls==0);
  foreach(var invalid in new[]{"",new string('x',9000),q.Encode().Replace(apps[0].Key,"other"),q.Encode().Replace(apps[0].Key,apps[1].Key),q.Encode().Replace(apps[0].Key,Setup.All.First(a=>a.Web).Key),q.Encode()+"\nBAD"}){
   bool rejected=false;try{Plan.Decode(invalid);}catch(InvalidDataException){rejected=true;}Assert(rejected);
  }
  var location=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"QueueTest-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(location);
  var file=Path.Combine(location,"q.dat");
  Plan.Save(file,q.Encode());Plan.Save(file,second.Encode());Assert(Plan.Load(file).Done==3);
  Assert(!Setup.ValidFile(runtimes[0],file)&&!Setup.ValidFile(runtimes[0],file+".bad"));
  foreach(var f in Directory.GetFiles(location))File.Delete(f);Directory.Delete(location);
  Console.WriteLine("Fila, retorno de instaladores, pausa, recusa e retomada OK");
 }

  static void Reliability23(){
  var brave=Setup.Find("Brave.Brave");var steam=Setup.Find("Valve.Steam");var discord=Setup.Find("Discord.Discord");
  foreach(var p in Setup.All.Where(x=>x.Wing||x.Web)){
   Uri u;Assert(Uri.TryCreate(Recovery23.Site(p),UriKind.Absolute,out u)&&u.Scheme=="https"&&u.UserInfo=="");
   Assert(Recovery23.Site(new Package("injetado",p.Key))==null);
  }
  Assert(Recovery23.Sources.Count==Build.Wing);
  Assert(Setup.All.Count(Recovery23.Direct)==3);
  foreach(string url in new[]{"file:///C:/X","https://github.com.evil.invalid/brave/brave-browser/releases/latest/download/BraveBrowserStandaloneSilentSetup.exe","https://fake@github.com/brave/brave-browser/releases/download/test/BraveBrowserStandaloneSilentSetup.exe","http://release-assets.githubusercontent.com/x","https://github.com:1234/brave/brave-browser/releases/test/BraveBrowserStandaloneSilentSetup.exe","https://github.com/fake/release/download/BraveBrowserStandaloneSilentSetup.exe","https://github.com/brave/brave-browser/releases/test/abc.exe"})
   Assert(!Recovery23.Allowed(brave,new Uri(url)));
  Assert(Recovery23.Allowed(brave,new Uri("https://github.com/brave/brave-browser/releases/latest/download/BraveBrowserStandaloneSilentSetup.exe")));
  Assert(Recovery23.Allowed(steam,new Uri("https://cdn.fastly.steamstatic.com/client/installer/SteamSetup.exe")));
  Assert(Recovery23.Allowed(discord,new Uri("https://discord.com/api/download?platform=win&arch=x64")));
  Assert(!Recovery23.Allowed(steam,new Uri("https://discord.com/api/download")));
  Assert(!Recovery23.RightSigner(brave,"Valve Corporation"));
  Assert(Recovery23.RightSigner(brave,"Brave Software, Inc."));
  foreach(int result in new[]{5,1602,1223,112,1603,Setup.InvalidPackage,unchecked((int)0x8A150011)})Assert(!Recovery23.Eligible(result));
  Assert(Recovery23.Eligible(Setup.NoWing));
  Assert(Recovery23.Exact("Brave   Brave.Brave   1.0",brave.Key));
  Assert(!Recovery23.Exact("Brave   Brave.Brave.Beta 1.0",brave.Key));
  Assert(Recovery23.Confirm(0,()=>false)==Recovery23.NotVerified);
  Assert(Recovery23.Confirm(0,()=>true)==0);
  Assert(Recovery23.Confirm(Recovery23.Already,()=>false)==Recovery23.NotVerified);
  Assert(Recovery23.Confirm(3010,()=>false)==3010);
  Assert(Recovery23.Confirm(1603,()=>true)==1603);
  var legacy=Plan.Decode("VTX4\nBrave.Brave|2|0");
  Assert(!legacy.Complete&&legacy.Jobs[0].Code==Recovery23.NotVerified);
  var plan=Plan.Create(new[]{brave,steam,discord});
  Assert(!Resume23.Can(plan));
  int calls=0;var report="";
  plan.Run(j=>++calls==1?0:3010,()=>calls>=2,()=>report=plan.Encode());
  Assert(Resume23.Can(plan)&&!plan.Complete&&plan.Done==1&&calls==2);
  var saved=Plan.Decode(report);
  string digest=Resume23.Bind("exe",plan,"c:\\temp",true);
  Assert(Resume23.Bind("exe",saved,"c:\\temp",true)==digest);
  Assert(Resume23.Bind("exe",saved,"c:\\temp",false)!=digest);
  Assert(Resume23.Bind("exe",saved,"c:\\test",true)!=digest);
  Assert(Resume23.Bind("edited",saved,"c:\\temp",true)!=digest);
  Assert(Resume23.TimeOk(TimeSpan.TicksPerHour,0,TimeSpan.TicksPerHour*2,TimeSpan.TicksPerHour+100));
  Assert(!Resume23.TimeOk(TimeSpan.TicksPerHour,0,TimeSpan.TicksPerHour*2,0));
  Assert(!Resume23.TimeOk(TimeSpan.TicksPerHour,0,TimeSpan.TicksPerDay*4,TimeSpan.TicksPerDay*3));
  saved.Jobs[1].State=InstallState.Present;saved.Jobs[1].Code=Recovery23.Already;
  Assert(!Resume23.Can(saved)&&Resume23.Bind("exe",saved,"c:\\temp",true)!=digest);
  calls=0;saved.Run(j=>{Assert(j.Item==discord);calls++;return 0;},()=>false,()=>{});
  Assert(calls==1&&saved.Complete);
  var offline=Plan.Create(new[]{brave,steam,discord});
  offline.Run(j=>j.Item==brave?Setup.NoWing:j.Item==steam?Recovery23.NotVerified:0,()=>false,()=>{});
  Assert(offline.Done==1&&!offline.Complete);
  Assert(Recovery23.Report(offline).Contains("Confirmados 1   |   Falhas 1   |   Pendências 1"));
  Assert(BraveBridge.ImportLabel("Selecionar arquivo")&&!BraveBridge.ImportLabel("Excluir dados"));
  Assert(Recovery23.CsvColumns("name,url,username,password,note"));
  Assert(!Recovery23.CsvColumns("name,url,username,username"));
  var temp=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Guid.NewGuid().ToString("N")+".csv");
  try{
   File.WriteAllText(temp,"url,username,password\n");Assert(!Recovery23.CsvHeader(temp));
   File.WriteAllText(temp,"name,url,username,password,note\r\nDummy,https://test.invalid/,demo,example,");Assert(Recovery23.CsvHeader(temp));
   File.WriteAllText(temp,"url,url,username,password\nx");Assert(!Recovery23.CsvHeader(temp));
  }finally{File.Delete(temp);}
  Console.WriteLine("2.3 • fontes, assinatura, CSV fictício, conferência, migração e retomada simulada OK");
 }

 static void Version24(){
  Func<string,string,string,bool> covers=(k,n,v)=>Setup.Covers(Setup.Find(k),n,v);
  Assert(covers("vcredist2005_x86.exe","Microsoft Visual C++ 2005 Redistributable","8.0.61001"));
  Assert(covers("vcredist2005_x64.exe","Microsoft Visual C++ 2005 Redistributable (x64)","8.0.61000"));
  Assert(!covers("vcredist2005_x86.exe","Microsoft Visual C++ 2005 Redistributable (x64)","8.0.61000"));
  Assert(covers("vcredist2010_x64.exe","Microsoft Visual C++ 2010  x64 Redistributable - 10.0.40219","10.0.40219"));
  Assert(covers("vcredist2010_x86.exe","Microsoft Visual C++ 2010  x86 Redistributable - 10.0.40219","10.0.40219"));
  int calls=0;var plan=Plan.Create(Setup.All.Where(x=>x.Local));plan.Run(j=>++calls%2==0?3010:0,()=>false,()=>{});
  Assert(calls==12&&Resume23.Can(Plan.Decode(plan.Encode())));
  calls=0;plan=Plan.Create(Setup.All.Where(x=>x.Local));plan.Run(j=>{calls++;return 1641;},()=>false,()=>{});Assert(calls==1);
  Assert(Ry.All.Length==127&&Ry.All.Select(x=>x.Tag).Distinct().Count()==127);
  foreach(var x in Ry.All){
   Assert(x.On.Count>0&&x.Title!=""&&x.Note!=""&&x.Level>=0&&x.Level<4&&!(x.Rec&&x.Level>0));
   foreach(var o in x.On.Concat(x.Off))Assert("SDXVTCP".IndexOf(o.K)>=0&&!string.Join(" ",o.A).Contains("vssadmin"));
   var s=Ry.Read(x,Ry.Sid);Assert(s.Good<=s.Total);
  }
  Assert(Ry.Policies.Length==187&&Ry.Policies.All(p=>p.Path.StartsWith("SOFTWARE\\Policies\\",StringComparison.OrdinalIgnoreCase)));
  foreach(var id in new[]{"WinDefend","RpcSs","mpssvc","","a & b","..\\x",null})Assert(!Ry.CanService(id));
  Assert(Ry.Order("on",new string('a',32),new[]{"Nagle"}).Split(' ').Length==5);
  Console.WriteLine("2.4 • fila contínua, Visual C++ 2005/2010, 127 ajustes lidos e políticas OK");
  Console.WriteLine("Ajustes já ativos neste PC: "+Ry.All.Count(x=>Ry.Read(x,Ry.Sid).Full)+" de "+Ry.All.Length);
 }
 [STAThread] static void Main(){
  Version24();
  Version25();
  Reliability23();
 Assert(Math.Abs(Logic.Avg(new double[]{-1,10,30})-20)<.001);
 Assert(Logic.Avg(new double[]{-1})==-1);
 Assert(Logic.Jitter(new double[]{-1,20,30,10})==15);
 Assert(Logic.Loss(new double[]{1,0,-1,-2})>33);
 Assert(Logic.Loss(new double[]{-2})==-1);
 Assert(Logic.Jitter(new double[]{-1,20,-1,10})==-1);
 Assert(SystemData.Probe(null).GetAwaiter().GetResult()==-2);
 int ping=SystemData.Probe(System.Net.IPAddress.Loopback).GetAwaiter().GetResult();
 Console.WriteLine("Loopback "+ping);
 if(ping==-3){
 Console.WriteLine("SKIP real ICMP - access denied");
 }else Assert(ping>=0);
 Assert(Logic.Loss(new double[]{-3,-2,20})==0);
 Assert(SystemData.Ram()[0]>0);
 Assert(SystemData.Cpu()!=null);
 var store=new Dictionary<int,int>();store[0]=0;var backups=new Dictionary<int,int>();
 var engine=new Engine(i=>store[i],(i,v)=>store[i]=v,i=>backups.ContainsKey(i)?backups[i]:-3,(i,v)=>backups.Add(i,v),i=>backups.Remove(i));
 Assert(engine.Apply(0,0)&&store[0]==1&&backups[0]==0);
 Assert(!engine.Apply(0,1));
 store[0]=0;Assert(!engine.Undo(0)&&backups.Count==1);
 store[0]=1;Assert(engine.Undo(0)&&store[0]==0&&backups.Count==0);
 store[0]=-1;Assert(engine.Apply(0,-1)&&engine.Undo(0)&&store[0]==-1);
 Assert(!engine.Apply(9999,0));
 Assert(!engine.Apply(0,0));
 Assert(Meter.Rate(400,300,2)==50&&Meter.Rate(100,200,1)<0);
 Assert(Meter.Rate(100,0,0)<0);
 Assert(Meter.CpuUse(new long[]{10,100},new long[]{30,200})==80);
 Assert(Meter.CpuUse(null,null)<0);
 var failed=new Engine(i=>0,(i,v)=>throw new Exception(),i=>-3,(i,v)=>throw new IOException(),i=>{});
 Assert(!failed.Apply(0,0));
 var sampleState=0;
 var isolated=new Engine(i=>sampleState,(i,v)=>sampleState=v,Engine.Backup,Engine.SaveBackup,i=>{});
 Assert(isolated.Apply(0,0)&&sampleState==1);
 Assert(Engine.Backup(0)==0);
 bool duplicate=false;try{Engine.SaveBackup(0,0);}catch(IOException){duplicate=true;}Assert(duplicate);
 Assert(isolated.Undo(0)&&sampleState==0);
 var file=Directory.GetFiles(Engine.Folder).Single();
 File.WriteAllText(file,"VTX1|Invalid|9");sampleState=1;
 Assert(Engine.Backup(0)==-2&&!isolated.Undo(0)&&sampleState==1);
 File.WriteAllText(file,"VTX1|AutoGameModeEnabled|0");Assert(Engine.Backup(0)==0);
 File.Delete(file);
 Assert(!engine.Apply(-1,1)&&!engine.Undo(1999));

 CareTests();Assert(Engine.Items.Length==57);
 Assert(Engine.Items.Select(x=>x.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()==57);
 Assert(Engine.Items.Take(6).Select(x=>x.Name).SequenceEqual(new[]{"AutoGameModeEnabled","EnableTransparency","AppCaptureEnabled","Enabled","TailoredExperiencesWithDiagnosticDataEnabled","ShowSyncProviderNotifications"}));
 Assert(Engine.Section("Otimizar").Count()==35&&Engine.Section("Privacidade").Count()==22);
 Assert(!Engine.Section("outra").Any());
 foreach(var i in Enumerable.Range(0,Engine.Items.Length)){
  int index=i;var choice=Engine.Items[i];
  Assert(choice.Valid(choice.Goal)&&!choice.Valid(-2)&&!choice.Valid(999));
  Assert((!choice.DefaultFor(0)||choice.DefaultFor(1))&&(!choice.DefaultFor(1)||choice.DefaultFor(2))&&!choice.DefaultFor(3)&&choice.Taste!=choice.DefaultFor(2));
  if(choice.Domain==0)Assert(choice.DefaultFor(2));if(choice.Input)Assert(choice.DefaultFor(1));
  if(choice.Level==2)Assert(!choice.DefaultFor(0));
  if(choice.Input)Assert(!choice.Valid(-1));
  foreach(int original in Enumerable.Range(-1,33).Where(v=>choice.Valid(v)&&v!=choice.Goal)){
   int current=original;
   var disk=new Engine(k=>current,(k,v)=>current=v,Engine.Backup,Engine.SaveBackup,Engine.Archive);
   Assert(disk.Apply(index,original)&&current==choice.Goal);
   Assert(Engine.Backup(i)==original);
   Assert(!disk.Apply(index,original));
   Assert(disk.Undo(i)&&current==original&&Engine.Backup(i)==-3);
  }
  var data=PresetFile.Encode(choice.Section,new[]{i});
  Assert(PresetFile.Decode(choice.Section,data).Single()==i);
 }
 foreach(string invalid in new[]{"","VTX-PROFILE-1|Otimizar\n../../out","VTX-PROFILE-1|Otimizar\nEnabled","VTX-PROFILE-1|Otimizar\nMouseSpeed\nMouseSpeed","VTX-PROFILE-1|Otimizar\npowershell.exe","VTX-PROFILE-1|Privacidade\nEnabled",new string('X',5000)}){
  bool bad=false;try{PresetFile.Decode("Otimizar",invalid);}catch(InvalidDataException){bad=true;}Assert(bad);
 }
 var mouse=Engine.Items.Single(a=>a.Name=="MouseSpeed");Assert(mouse.Valid(2)&&!mouse.Valid(3)&&mouse.Goal==0);
 var speed=Engine.Items.Single(a=>a.Name=="KeyboardSpeed");Assert(speed.Valid(31)&&!speed.Valid(32)&&speed.Goal==31);
 var delay=Engine.Items.Single(a=>a.Name=="KeyboardDelay");Assert(delay.Valid(3)&&!delay.Valid(4)&&delay.Goal==0);
 int state=0;int saved=-3;var changed=new Engine(i=>state,(i,v)=>state=v,i=>saved,(i,v)=>{saved=v;state=1;},i=>{});
 Assert(!changed.Apply(0,0));
 var stale=new Engine(i=>1,(i,v)=>throw new Exception(),i=>0,(i,v)=>{},i=>{});
 Assert(!stale.Undo(0,-1));
 Console.WriteLine("57 ajustes verificados por simulação e arquivos reais de backup.");

 foreach(var tempFile in Directory.GetFiles(Engine.Folder,"restaurado-*.bak"))File.Delete(tempFile);
 Directory.Delete(Engine.Folder);Directory.Delete(Path.GetDirectoryName(Engine.Folder));
 ReleaseTests();
#if TOOLS
#endif
#if FINAL
 ReadyTests();
#endif
 var rawTemp=new byte[40];rawTemp[0]=40;rawTemp[4]=40;rawTemp[12]=1;rawTemp[26]=37;
 Assert(Thermal.Decode(rawTemp,40)==37);Assert(Thermal.Decode(rawTemp,30)==null);
 rawTemp[27]=128;Assert(Thermal.Decode(rawTemp,40)==null);
 rawTemp[27]=0;rawTemp[12]=2;Assert(Thermal.Decode(rawTemp,40)==null);
 Assert(NetChange.Canonical("1.1.1.1, 1.0.0.1")=="1.1.1.1,1.0.0.1");
 foreach(string bad in new[]{"127.1","google","1.1.1.1;cmd","1.1.1.1\nwhoami","1.2.3.256","1.2.3","::1"}) Assert(NetChange.Canonical(bad)==null);
 Assert(TuneMap.Ids.Length==114 && TuneMap.Ids.Distinct().Count()==114);
 foreach(string id in TuneMap.Ids){var detail=SystemStateDetector.Detail(id);Assert(detail.Length>10&&detail.Contains(id));}
 Assert(TuneMap.Ids.Length==TuneMap.Names.Length);
 Assert(StartupEntry.Valid("Steam")&&!StartupEntry.Valid("a\nb")&&!StartupEntry.Valid(""));
 var ata=new byte[512];ata[2]=194;ata[7]=33;Assert(Thermal.Smart(ata)==33);ata[7]=255;Assert(Thermal.Smart(ata)==null);Assert(Thermal.Smart(new byte[32])==null);
 foreach(var server in NetChange.Servers)Assert(NetChange.Canonical(server)==server);
 Assert(NetChange.Servers.Length==NetChange.Names.Length&&NetChange.Servers.Length==11);
 var nv=new byte[560];nv[0]=48;nv[4]=48;nv[8]=3;nv[12]=2;nv[16]=2;nv[24]=40;nv[29]=2;nv[49]=54;nv[50]=1;
 Assert(Thermal.DecodeNvme(nv,nv.Length)==37);Assert(Thermal.DecodeNvme(nv,559)==null);nv[24]=90;Assert(Thermal.DecodeNvme(nv,nv.Length)==null);nv[24]=40;nv[50]=255;Assert(Thermal.DecodeNvme(nv,nv.Length)==null);
 Assert(SystemStateDetector.Detail("MouseAcceleration").Contains("MouseSpeed"));
 Assert(BraveBridge.ManagerPage("brave://password-manager/settings"));Assert(BraveBridge.ManagerPage("chrome://password-manager/settings"));
 foreach(var url in new[]{null,"","https://example.com/password-manager/settings","brave://password-manager/settings.evil","brave://password-manager/settings?url=foo","brave://evil/password-manager/settings","brave://password-manager/settings\n"})Assert(!BraveBridge.ManagerPage(url));
 foreach(int j in new[]{1,9,10}){var servers=NetChange.Servers[j].Split(',');Assert(servers.Length==2);int last=j==1?1:j-7;Assert(servers[0]==string.Join(".",1,1,1,last));Assert(servers[1]==string.Join(".",1,0,0,last));}
 Assert(Setup.ChooseFolder(new[]{"A","B","C"},dir=>true,file=>file.StartsWith("C"))=="C");
 Assert(Setup.ChooseFolder(new[]{"A","B","C"},dir=>false,file=>false)=="B");
 Assert(Setup.ChooseFolder(new[]{"A","B","C"},dir=>true,file=>true)=="A");
 Assert(Setup.Find("CrystalDewWorld.CrystalDiskMark").Match(new[]{"CrystalDiskMark 9"})!=null);
 Assert(ReferenceEquals(Brand.B("aabbcc"),Brand.B("AABBCC"))&&Brand.B("aabbcc").IsFrozen);
 QueueTests(); BackupTests(); Console.WriteLine("PASSED "+n);
 }
}
