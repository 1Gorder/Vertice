// SPDX-License-Identifier: AGPL-3.0-only
// Vértice • 16/12/2026 • adaptação de SystemStateDetector do RyTuneX. Licença integral em TuneMap.License.
// Vértice — pós-formatação, ajustes e diagnóstico do Windows x64. C# / WPF .NET Framework 4.8.
// Compilação: build/Compilar.ps1.
using System;
using System.IO;
using System.Text;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Diagnostics;
using Microsoft.Win32;
using System.Reflection;
using System.Windows.Controls.Primitives;
using System.Windows.Shell;

using TextFieldParser=Microsoft.VisualBasic.FileIO.TextFieldParser;
[assembly:AssemblyTitle("Vértice")]
[assembly:AssemblyVersion(Build.Version+".0")]
[assembly:AssemblyProduct("Vértice")]
[assembly:AssemblyDescription("Diagnóstico local de hardware e conexão")]


static class Build{
 public const string Version="2.7.0";
#if FINAL
 public const string Tag="25";
#elif TOOLS
 public const string Tag="09";
#else
 public const string Tag="08";
#endif
#if FINAL
 public const int Wing=33,Web=5;
#else
 public const int Wing=16,Web=5;
#endif
 public const int Catalog=Wing+Web+12;
}
sealed class GpuProbe:IDisposable {
 [DllImport("pdh.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]static extern uint PdhOpenQueryW(string src,IntPtr data,out IntPtr query);
 [DllImport("pdh.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]static extern uint PdhAddEnglishCounterW(IntPtr q,string path,IntPtr data,out IntPtr counter);
 [DllImport("pdh.dll")]static extern uint PdhCollectQueryData(IntPtr q);
 [DllImport("pdh.dll",ExactSpelling=true)]static extern uint PdhGetFormattedCounterArrayW(IntPtr counter,uint format,ref uint size,out uint count,IntPtr items);
 [DllImport("pdh.dll")]static extern uint PdhCloseQuery(IntPtr q);
 [StructLayout(LayoutKind.Sequential)]struct Item{public IntPtr Name;public uint Status;public double Value;}
 IntPtr query,counter;
 bool tried;
 public static double Peak(string[] labels,double[] values){
  var totals=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
  for(int i=0;i<labels.Length;i++){
   var label=labels[i]??"";int pos=label.IndexOf("_luid_",StringComparison.OrdinalIgnoreCase);
   if(pos<0||label.IndexOf("engtype_3D",StringComparison.OrdinalIgnoreCase)<0||!(values[i]>=0&&values[i]<=100))continue;
   string key=label.Substring(pos).Split('#')[0];double old;totals.TryGetValue(key,out old);totals[key]=old+values[i];
  }
  return Math.Min(100,totals.Values.DefaultIfEmpty(-1).Max());
 }
 public double Sample(){
  try{
   if(!tried){tried=true;if(PdhOpenQueryW(null,IntPtr.Zero,out query)!=0)return -1;
    if(PdhAddEnglishCounterW(query,@"\GPU Engine(*)\Utilization Percentage",IntPtr.Zero,out counter)!=0)return -1;}
   if(counter==IntPtr.Zero||PdhCollectQueryData(query)!=0)return -1;
   uint size=0,n=0;PdhGetFormattedCounterArrayW(counter,512,ref size,out n,IntPtr.Zero);
   if(size==0||size>8388608)return -1;
   int allocated=(int)size;var buf=Marshal.AllocHGlobal(allocated);
   try{
    if(PdhGetFormattedCounterArrayW(counter,512,ref size,out n,buf)!=0||n>50000)return -1;
    int len=Marshal.SizeOf(typeof(Item));if(n*len>allocated)return -1;
    var names=new List<string>();var vals=new List<double>();
    for(int i=0;i<n;i++){
     var item=(Item)Marshal.PtrToStructure(IntPtr.Add(buf,i*len),typeof(Item));
     if(item.Status>1||item.Name==IntPtr.Zero)continue;
     names.Add(Marshal.PtrToStringUni(item.Name));vals.Add(item.Value);
    }
    return Peak(names.ToArray(),vals.ToArray());
   }finally{Marshal.FreeHGlobal(buf);}
  }catch{return -1;}
 }
 public void Dispose(){if(query!=IntPtr.Zero)PdhCloseQuery(query);query=counter=IntPtr.Zero;tried=false;}
}
static class Health{
 public static string Level(int x)=>x==0?"Saudável":x==1?"Atenção":x==2?"Falha":"Indisponível";
 internal static string Query(string ns,string sql,Action<System.Management.ManagementBaseObject> read){
  try{
   var options=new System.Management.EnumerationOptions{ReturnImmediately=true,Rewindable=false,Timeout=TimeSpan.FromSeconds(4)};
   using(var query=new System.Management.ManagementObjectSearcher(new System.Management.ManagementScope(@"\\.\"+ns),new System.Management.ObjectQuery(sql),options))
   using(var result=query.Get())foreach(System.Management.ManagementBaseObject row in result)using(row)read(row);
   return "";
  }catch(UnauthorizedAccessException){return "acesso negado";}catch(System.Management.ManagementException e){return e.ErrorCode==System.Management.ManagementStatus.AccessDenied?"acesso negado":"consulta WMI indisponível";}catch(Exception){return "falha de consulta";}
 }
}

static class Logic {
 public static readonly CultureInfo Pt=CultureInfo.GetCultureInfo("pt-BR");
 public static double Avg(IEnumerable<double> seq)=>seq.Where(v=>v>=0).DefaultIfEmpty(-1).Average();
 public static double Jitter(IEnumerable<double> seq){
  double last=-1,sum=0;int n=0;
  foreach(double v in seq){if(v>=0 && last>=0){sum+=Math.Abs(v-last);n++;}last=v;}
  return n==0?-1:sum/n;
 }
 public static double Loss(IEnumerable<double> seq){
  int total=0, lost=0;foreach(var v in seq){if(v< -1)continue;total++;if(v==-1)lost++;}
  return total==0?-1:100.0*lost/total;
 }
 public static string F(double d,string unit)=>d<0?"—":d.ToString("0.0",Pt)+unit;
 public static string Frames(TextReader input){
  var list=new List<double>();
  using(var csv=new TextFieldParser(input)){
   csv.SetDelimiters(",");csv.HasFieldsEnclosedInQuotes=true;
   string[] h=csv.ReadFields()??new string[0];
   int i=Array.FindIndex(h,x=>string.Equals(x,"MsBetweenPresents",StringComparison.OrdinalIgnoreCase));
   if(i<0)i=Array.FindIndex(h,x=>string.Equals(x,"FrameTime",StringComparison.OrdinalIgnoreCase));
   if(i<0)throw new InvalidDataException("Procure um CSV com MsBetweenPresents ou FrameTime em ms.");
   int[] keys=new[]{"Application","ProcessID","SwapChainAddress"}.Select(x=>Array.FindIndex(h,z=>z.Equals(x,StringComparison.OrdinalIgnoreCase))).Where(x=>x>=0).ToArray();
   string target=null;int rows=0;
   while(!csv.EndOfData){
    var cols=csv.ReadFields();double d;
    if(++rows>1000000)throw new InvalidDataException("Use até um milhão de linhas por arquivo.");
    if(cols==null||cols.Length!=h.Length||!double.TryParse(cols[i],NumberStyles.Float,CultureInfo.InvariantCulture,out d)||d<=0||double.IsInfinity(d)||double.IsNaN(d))continue;
    var key=string.Join("\t",keys.Select(k=>cols[k]));
    if(target!=null&&target!=key)throw new InvalidDataException("Há múltiplos processos ou fluxos de quadros. Exporte só o jogo e um fluxo por vez.");
    target=key;list.Add(d);
   }
  }
  if(list.Count<2)throw new InvalidDataException("Faltam intervalos de quadro válidos.");
  list.Sort();
  return list.Count.ToString("N0",Pt)+" intervalos   •   "+F(1000/list.Average()," FPS médios")+"   •   P99 "+F(list[(int)Math.Ceiling(list.Count*.99)-1]," ms")+"   •   "+list.Count(x=>x>=50)+" intervalos de 50 ms ou mais";
 }
}
static class SystemData {
 [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
 [StructLayout(LayoutKind.Sequential)] struct Mem {public uint size,load;public ulong total,free,p1,p2,p3,p4,p5;}
 [DllImport("kernel32.dll")]static extern bool GlobalMemoryStatusEx(ref Mem m);
 [DllImport("user32.dll")]public static extern bool RegisterHotKey(IntPtr w,int id,uint mod,uint key);
 [DllImport("user32.dll")]public static extern bool UnregisterHotKey(IntPtr w,int id);
 public static long[] Cpu(){long i,k,u;return GetSystemTimes(out i,out k,out u)?new[]{i,k+u}:null;}
 public static double[] Ram(){
  Mem m=new Mem();m.size=(uint)Marshal.SizeOf(typeof(Mem));
  if(!GlobalMemoryStatusEx(ref m))return new double[]{-1,-1};
  return new[]{(m.total-m.free)/1073741824.0,m.total/1073741824.0};
 }
 public static IPAddress Router(){
  try{return NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up && (n.NetworkInterfaceType==NetworkInterfaceType.Ethernet||n.NetworkInterfaceType==NetworkInterfaceType.Wireless80211))
  .SelectMany(n=>n.GetIPProperties().GatewayAddresses).Select(g=>g.Address).FirstOrDefault(i=>i.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork&&!i.Equals(IPAddress.Any));}catch{return null;}
 }
 public static async Task<int> Probe(IPAddress a){
  if(a==null)return -2;
  try{using(var p=new Ping()){var r=await p.SendPingAsync(a,800).ConfigureAwait(false);return r.Status==IPStatus.Success?(int)r.RoundtripTime:r.Status==IPStatus.TimedOut?-1:-2;}}catch(Exception ex){var cause=ex.GetBaseException() as System.ComponentModel.Win32Exception;return cause!=null&&cause.NativeErrorCode==5?-3:-2;}
 }
 public static string[] Values(string key,string value){
  var result=new List<string>();
  try{using(var reg=Registry.LocalMachine.OpenSubKey(key)){
   if(reg!=null)foreach(var name in reg.GetSubKeyNames()){
    try{using(var child=reg.OpenSubKey(name)){var v=child?.GetValue(value) as string;if(!string.IsNullOrWhiteSpace(v))result.Add(v.Trim());}}catch{}
   }
  }}catch{}
  return result.Distinct().ToArray();
 }
 // O Registro guarda placas que já saíram do PC. Aqui entram só as que o Windows vê conectadas agora.
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct Screen{public int size;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string name;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string text;public uint flags;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string id;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string key;}
 [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="EnumDisplayDevicesW")]static extern bool EnumDisplayDevices(string device,uint i,ref Screen s,uint flags);
 static string[] present;
 public static string[] Gpus(bool again=false){
  if(present!=null&&!again)return present;var found=new List<string>();
  Health.Query(@"root\cimv2","SELECT Name, PNPDeviceID FROM Win32_VideoController",x=>{var n=Convert.ToString(x["Name"]);if(Convert.ToString(x["PNPDeviceID"]).StartsWith("PCI\\",StringComparison.OrdinalIgnoreCase)&&n!="")found.Add(n.Trim());});
  if(found.Count==0)try{var s=new Screen();s.size=Marshal.SizeOf(typeof(Screen));for(uint i=0;i<32&&EnumDisplayDevices(null,i,ref s,0);i++)if((s.id??"").StartsWith("PCI\\",StringComparison.OrdinalIgnoreCase))found.Add(s.text.Trim());}catch{}
  return present=found.Distinct().OrderBy(GpuRank).ToArray();
 }
 // A placa dedicada vem antes do vídeo integrado do processador.
 public static int GpuRank(string name){
  var n=(name??"").ToUpperInvariant();if(n.Contains("NVIDIA")||n.Contains("GEFORCE"))return 0;
  if(n.Contains("RADEON")&&!System.Text.RegularExpressions.Regex.IsMatch(n,@"RADEON(\(TM\))?( RX)?( VEGA)?( \d+M?)? GRAPHICS"))return 1;
  return n.Contains("ARC")?1:n.Contains("RADEON")||n.Contains("INTEL")?2:3;
 }
 public static bool Maker(string vendor){var g=Gpus();return g.Length==0||g.Any(x=>{var n=x.ToUpperInvariant();return vendor=="NVIDIA"?n.Contains("NVIDIA")||n.Contains("GEFORCE"):vendor=="AMD"?n.Contains("AMD")||n.Contains("RADEON"):n.Contains("INTEL");});}
 static string Board(string name){try{using(var k=Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS"))return (Convert.ToString(k?.GetValue(name))??"").Trim();}catch{return "";}}
 public static string Inventory(){
  var cpu=Values(@"HARDWARE\DESCRIPTION\System\CentralProcessor","ProcessorNameString");var gpu=Gpus(true);string board=(Board("BaseBoardManufacturer")+" "+Board("BaseBoardProduct")).Trim(),bios=Board("BIOSVersion");
  return "Processador\n"+(cpu.FirstOrDefault()?.Trim()??"Indisponível")+"\n\nPlaca de vídeo\n"+(gpu.Length==0?"Indisponível":string.Join("\n",gpu))+"\n\nMemória\n"+Logic.F(Ram()[1]," GB utilizáveis")+(board==""?"":"\n\nPlaca-mãe\n"+board+(bios==""?"":"   ·   BIOS "+bios));
 }
}

static class Brand {
 static readonly Dictionary<string,SolidColorBrush> palette=new Dictionary<string,SolidColorBrush>(StringComparer.OrdinalIgnoreCase);
 public static SolidColorBrush B(string hex){
  lock(palette){
   if(palette.TryGetValue(hex,out var brush))return brush;
   brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex));brush.Freeze();
   if(palette.Count<256)palette.Add(hex,brush);
   return brush;
  }
 }
 public static DrawingImage Logo(){
  var d=new DrawingGroup();
  using(var g=d.Open()){
   g.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,100,100));
   g.DrawGeometry(new LinearGradientBrush(B("57F7FF").Color,B("157CFF").Color,55),null,Geometry.Parse("M2,18 L30,18 53,64 39,91Z"));
   g.DrawGeometry(new LinearGradientBrush(B("BC5DFF").Color,B("374BFF").Color,60),null,Geometry.Parse("M40,91 L68,7 98,7 59,91Z"));
   g.DrawGeometry(B("83A4FF"),null,Geometry.Parse("M40,91 L68,7 80,7Z"));

  }
  d.Freeze();return new DrawingImage(d);
 }
 public static void Icon(string path){
  using(var file=new BinaryWriter(File.Create(path))){
   int[] sizes={16,20,24,32,48,64,128,256};
   file.Write((short)0);file.Write((short)1);file.Write((short)sizes.Length);
   var images=new List<byte[]>();int offset=6+sizes.Length*16;
   foreach(int n in sizes){
    var v=new DrawingVisual();using(var c=v.RenderOpen())c.DrawImage(Logo(),new Rect(0,0,n,n));
    var bitmap=new RenderTargetBitmap(n,n,96,96,PixelFormats.Pbgra32); bitmap.Render(v);
    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
    var data=new MemoryStream();png.Save(data);var bytes=data.ToArray();images.Add(bytes);
    file.Write((byte)n);file.Write((byte)n);file.Write((short)0);file.Write((short)1);file.Write((short)32);file.Write(bytes.Length);file.Write(offset);offset+=bytes.Length;
   }
   foreach(var img in images)file.Write(img);
  }
 }
}
sealed class Choice {
 public readonly string Title,Note,Path,Name,Icon;
 public readonly int Goal,Level,Domain;
 public Choice(string title,string note,string path,string name,int level,string icon,int goal,int domain){
  Title=title;Note=note;Path=path;Name=name;Level=level;Icon=icon;Goal=goal;Domain=domain;
 }
 public string Section=>Domain==1?"Privacidade":"Otimizar";
 public bool Input=>Name=="MouseSpeed"||Name=="KeyboardDelay"||Name=="KeyboardSpeed";
 public int Limit=>Name=="LaunchTo"?4:Name=="Hidden"?2:Name=="MouseSpeed"?2:Name=="KeyboardDelay"?3:Name=="KeyboardSpeed"?31:1;
 public bool Valid(int v)=>v>=(Input?0:-1)&&v<=Limit&&((Name!="LaunchTo"&&Name!="Hidden")||v!=0);
 static readonly HashSet<string> Personal=new HashSet<string>("UseCompactMode EnableSnapAssistFlyout EnableSnapBar AppsUseLightTheme SystemUsesLightTheme TaskbarAl LaunchTo Hidden ShowTaskViewButton EnthusiastMode NoToastApplicationNotification DisableNotificationCenter EnableAutocorrection EnableSpellchecking ShowRecent ShowFrequent NoToastApplicationNotificationOnLockScreen RotatingLockScreenEnabled EnableTextPrediction".Split(' '));
 static readonly HashSet<string> Daily=new HashSet<string>("MouseSpeed KeyboardDelay KeyboardSpeed GameDVR_DXGIHonorFSEWindowsCompatible GameDVR_FSEBehavior GameDVR_FSEBehaviorMode GameDVR_HonorUserFSEBehaviorMode TaskbarEndTask PeopleBand TaskbarMn Disabled ShowSyncProviderNotifications SilentInstalledAppsEnabled SystemPaneSuggestionsEnabled OemPreInstalledAppsEnabled PreInstalledAppsEnabled SubscribedContent-310093Enabled SubscribedContent-338393Enabled BingSearchEnabled DisableSearchBoxSuggestions".Split(' '));
 // Aparência e hábitos ficam a critério da pessoa. O Windows 11 protege o botão de Widgets; em Recursos há um ajuste que funciona.
 public bool Taste=>Personal.Contains(Name)||Name=="TaskbarDa";
 // 0 Seguro, 1 Recomendado, 2 Máximo. Cada perfil contém o anterior. 3 é a seleção manual.
 public bool DefaultFor(int p)=>!Taste&&(p==2||p==1&&(Level<2||Daily.Contains(Name))||p==0&&Level<2);
 public string Tier=>Taste?"Gosto pessoal":DefaultFor(0)?"Seguro":DefaultFor(1)?"Recomendado":"Máximo";
 public string Describe(int v){
  if(!Valid(v))return "Indisponível";
  if(v==-1)return "Padrão do Windows";
  if(Name=="Hidden")return v==1?"Visíveis":"Ocultos";
  if(Name=="LaunchTo")return v==1?"Este Computador":v==2?"Início":"Opção "+v;
  if(Name=="KeyboardDelay")return v==0?"Espera mínima":v==3?"Espera máxima":"Espera "+v+" de 3";
  if(Name=="KeyboardSpeed")return v==31?"Velocidade máxima":v==0?"Velocidade mínima":"Velocidade "+v+" de 31";
  if(Name=="MouseSpeed")return v==0?"Desligada":"Nível "+v;
  if(Name=="AppsUseLightTheme"||Name=="SystemUsesLightTheme")return v==0?"Escuro":"Claro";
  if(Name=="TaskbarAl")return v==0?"Esquerda":"Centro";
  if(Name=="HideFileExt")return v==0?"Visíveis":"Ocultas";
  if(Name=="DisallowShaking")return v==1?"Bloqueado":"Permitido";
  return v==1?"Ligado":"Desligado";
 }
}
static class PresetFile {
 const string Header="VTX-PROFILE-1|";
 public static string Encode(string section,IEnumerable<int> selection){
  var indices=selection.Distinct().OrderBy(i=>i).ToArray();
  if(indices.Length==0||indices.Except(Engine.Section(section)).Any())throw new InvalidDataException();
  return Header+section+"\n"+string.Join("\n",indices.Select(i=>Engine.Items[i].Name));
 }
 public static int[] Decode(string section,string text){
  if(string.IsNullOrEmpty(text)||text.Length>4096)throw new InvalidDataException();
  var lines=text.Replace("\r\n","\n").Split('\n');
  if(lines.Length<2||lines[0]!=Header+section||lines.Length>Engine.Items.Length+1)throw new InvalidDataException();
  var allowed=Engine.Section(section).ToDictionary(i=>Engine.Items[i].Name,i=>i,StringComparer.Ordinal);
  var result=new HashSet<int>();
  foreach(var line in lines.Skip(1)){
   int i;if(!allowed.TryGetValue(line,out i)||!result.Add(i))throw new InvalidDataException();
  }
  return result.OrderBy(i=>i).ToArray();
 }
}
static class InputOptions {
 [DllImport("user32.dll",ExactSpelling=true,SetLastError=true)]
 static extern bool SystemParametersInfoW(uint action,uint param,[In,Out] int[] data,uint flags);
 static int[] Fetch(Choice a){
  int[] data=new int[3];
  uint code=a.Name=="MouseSpeed"?3u:a.Name=="KeyboardDelay"?22u:a.Name=="KeyboardSpeed"?10u:0u;
  if(code==0||!SystemParametersInfoW(code,0,data,0))throw new IOException();
  return data;
 }
 public static int Read(Choice a){
  int value=Fetch(a)[a.Name=="MouseSpeed"?2:0];
  return a.Valid(value)?value:-2;
 }
 public static void Write(Choice a,int value){
  if(!a.Input||!a.Valid(value))throw new InvalidDataException();
  bool ok;
  if(a.Name=="MouseSpeed"){
   var values=Fetch(a);values[2]=value;
   ok=SystemParametersInfoW(4,0,values,3);
  }else ok=SystemParametersInfoW(a.Name=="KeyboardDelay"?23u:11u,(uint)value,null,3);
  if(!ok)throw new IOException();
 }
}
static class ShellRefresh {
 [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern IntPtr SendMessageTimeout(IntPtr window,uint message,IntPtr wParam,string lParam,uint flags,uint timeout,out IntPtr result);
 [DllImport("shell32.dll")]
 static extern void SHChangeNotify(int eventId,uint flags,IntPtr first,IntPtr second);
 const uint SettingChange=0x001A,AbortIfHung=0x0002,TimeoutMs=2000;
 const int AssociationChanged=0x08000000;
 // Avisa o Explorer e os apps para relerem as preferências sem exigir novo login.
 public static void Notify(){
  System.Threading.Tasks.Task.Run(()=>{
   foreach(var area in new[]{"ImmersiveColorSet","TraySettings","Policy"}){
    IntPtr result;SendMessageTimeout(new IntPtr(0xFFFF),SettingChange,IntPtr.Zero,area,AbortIfHung,TimeoutMs,out result);
   }
   SHChangeNotify(AssociationChanged,0,IntPtr.Zero,IntPtr.Zero);
  });
 }
}
sealed class Engine {
 public static readonly Choice[] Items={
  new Choice("Modo de Jogo","Ativar o Modo de Jogo do Windows.",@"Software\Microsoft\GameBar","AutoGameModeEnabled",0,"gamepad-2",1,0),
  new Choice("Efeitos de transparência","Usar fundos opacos nas superfícies do Windows.",@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","EnableTransparency",1,"layers",0,2),
  new Choice("Captura de jogos","Desligar a captura pela Game Bar. Pode afetar gravações manuais.",@"Software\Microsoft\Windows\CurrentVersion\GameDVR","AppCaptureEnabled",2,"video",0,0),
  new Choice("ID de publicidade","Limitar a personalização de anúncios nos aplicativos.",@"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo","Enabled",1,"badge-info",0,1),
  new Choice("Experiências personalizadas","Desligar sugestões com base em dados de diagnóstico.",@"Software\Microsoft\Windows\CurrentVersion\Privacy","TailoredExperiencesWithDiagnosticDataEnabled",0,"wand-sparkles",0,1),
  new Choice("Sugestões no Explorador","Ocultar notificações do provedor de sincronização no Explorador.",@"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Advanced","ShowSyncProviderNotifications",2,"layout-grid",0,1),
  new Choice("Aceleração do ponteiro","Desativar a aceleração do Windows. Mantém o DPI do mouse.",@"Control Panel\Mouse","MouseSpeed",2,"mouse",0,0),
  new Choice("Espera para repetir teclas","Usar a menor espera até uma tecla mantida começar a repetir.",@"Control Panel\Keyboard","KeyboardDelay",2,"clock-3",0,0),
  new Choice("Velocidade de repetição","Usar a maior velocidade de repetição ao manter uma tecla pressionada.",@"Control Panel\Keyboard","KeyboardSpeed",2,"zap",31,0),
  new Choice("Dicas da Game Bar","Ocultar o painel de dicas da Game Bar ao iniciar um jogo.",@"Software\Microsoft\GameBar","ShowStartupPanel",0,"gamepad-2",0,0),
  new Choice("Áudio dos clipes","Desativar a gravação de áudio nos clipes da Game Bar.",@"Software\Microsoft\Windows\CurrentVersion\GameDVR","AudioCaptureEnabled",2,"mic-off",0,0),
  new Choice("Cursor nos clipes","Ocultar o ponteiro nas capturas da Game Bar.",@"Software\Microsoft\Windows\CurrentVersion\GameDVR","CursorCaptureEnabled",2,"mouse",0,0),
  new Choice("Botão do controle","Impedir que o botão Xbox do controle abra a Game Bar.",@"Software\Microsoft\GameBar","UseNexusForGameBarEnabled",2,"gamepad-2",0,0),
  new Choice("Extensões de arquivos","Exibir extensões de tipos conhecidos no Explorador.",@"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Advanced","HideFileExt",1,"layout-grid",0,2),
  new Choice("Explorador compacto","Diminuir o espaço entre itens nas listas do Explorador.",@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced","UseCompactMode",2,"list-checks",1,2),
  new Choice("Agitar a barra de título","Evitar que sacudir uma janela minimize as outras.",@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced","DisallowShaking",0,"panels-top-left",1,2),
  new Choice("Layouts de janela","Ocultar os layouts ao passar o mouse sobre o botão de maximizar.",@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced","EnableSnapAssistFlyout",2,"panels-top-left",0,2),
  new Choice("Widgets na barra de tarefas","Ocultar o botão Widgets. O recurso continua instalado.",@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced","TaskbarDa",0,"blocks",0,2),
  new Choice("Uso de aplicativos","Desligar o acompanhamento de aberturas usado pelo Iniciar.",@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced","Start_TrackProgs",0,"activity",0,1),
  new Choice("Arquivos recentes","Ocultar os arquivos recentes no acesso rápido. O histórico é preservado.",@"Software\Microsoft\Windows\CurrentVersion\Explorer","ShowRecent",2,"history",0,1),
  new Choice("Pastas frequentes","Ocultar as pastas frequentes no acesso rápido do Explorador.",@"Software\Microsoft\Windows\CurrentVersion\Explorer","ShowFrequent",2,"layout-grid",0,1),
  new Choice("Histórico de pesquisa","Desativar o histórico local da Pesquisa do Windows.",@"Software\Microsoft\Windows\CurrentVersion\SearchSettings","IsDeviceSearchHistoryEnabled",2,"search",0,1),
  new Choice("Dicas do Windows","Desligar dicas e sugestões de uso do sistema.",@"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager","SoftLandingEnabled",1,"badge-info",0,1),
  new Choice("Estatísticas de digitação","Desativar os insights de digitação do Windows.",@"Software\Microsoft\Input\Settings","InsightsEnabled",0,"chart-no-axes-column",0,1),
  new Choice("Sugestões de configuração","Ocultar lembretes para concluir a configuração do dispositivo.",@"SOFTWARE\Microsoft\Windows\CurrentVersion\UserProfileEngagement","ScoobeSystemSettingEnabled",0,"settings",0,1),
  new Choice("Aplicativos sugeridos","Restringir instalações silenciosas de apps sugeridos pelo Windows.",@"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager","SilentInstalledAppsEnabled",2,"package",0,1),
  new Choice("Dicas na tela de bloqueio","Ocultar sugestões sobre a imagem da tela de bloqueio.",@"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager","RotatingLockScreenOverlayEnabled",1,"layers",0,1),
  new Choice("Tema escuro nos aplicativos","Usar o tema escuro nos aplicativos compatíveis.",@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",2,"layers",0,2),
  new Choice("Tema escuro no sistema","Usar o tema escuro nos menus do Windows.",@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","SystemUsesLightTheme",2,"layers",0,2),
  new Choice("Alinhamento dos aplicativos","Alinhar os ícones da barra de tarefas à esquerda.",@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced","TaskbarAl",2,"layout-grid",0,2),
  new Choice("Barra de encaixe","Ocultar a barra de layouts ao arrastar uma janela para o topo.",@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced","EnableSnapBar",2,"panels-top-left",0,2),
  new Choice("Correção automática","Desativar a correção automática do teclado virtual do Windows.",@"SOFTWARE\Microsoft\TabletTip\1.7","EnableAutocorrection",2,"list-checks",0,2),
  new Choice("Verificação ortográfica","Desativar o realce de erros ortográficos no teclado virtual.",@"SOFTWARE\Microsoft\TabletTip\1.7","EnableSpellchecking",2,"list-checks",0,2),
  new Choice("Explorador em Este Computador","Abrir o Explorador diretamente nas unidades do PC.",@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced","LaunchTo",2,"hard-drive",1,2),
  new Choice("Itens ocultos","Mostrar arquivos e pastas ocultos sem exibir arquivos protegidos do sistema.",@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced","Hidden",2,"eye",1,2),
  new Choice("Visão de tarefas","Ocultar o botão da barra de tarefas. Win + Tab continua disponível.",@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced","ShowTaskViewButton",2,"panels-top-left",0,2),
  new Choice("Detalhes de transferência","Expandir os detalhes das operações de cópia no Explorador.",@"Software\Microsoft\Windows\CurrentVersion\Explorer\OperationStatusManager","EnthusiastMode",2,"list-checks",1,2),
  new Choice("Sugestões no Iniciar","Reduzir sugestões de aplicativos no menu Iniciar.",@"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager","SystemPaneSuggestionsEnabled",2,"layout-grid",0,1),
  new Choice("Aplicativos do fabricante","Limitar ofertas de apps do fabricante para esta conta.",@"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager","OemPreInstalledAppsEnabled",2,"package",0,1),
  new Choice("Pré-instalação de aplicativos","Restringir a oferta de aplicativos pré-instalados para este usuário.",@"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager","PreInstalledAppsEnabled",2,"package-open",0,1),
  new Choice("Boas-vindas após atualizações","Reduzir as sugestões exibidas depois de atualizar o Windows.",@"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager","SubscribedContent-310093Enabled",2,"badge-info",0,1),
  new Choice("Sugestões nas Configurações","Reduzir o conteúdo sugerido nas Configurações do Windows.",@"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager","SubscribedContent-338393Enabled",2,"settings",0,1),
  new Choice("Imagens na tela de bloqueio","Desligar a rotação de imagens do Destaque do Windows na tela de bloqueio.",@"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager","RotatingLockScreenEnabled",2,"layers",0,1),
  new Choice("Finalizar tarefa pela barra","Adicionar a opção de finalizar tarefas ao menu da barra de tarefas.",@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\TaskbarDeveloperSettings","TaskbarEndTask",2,"panels-top-left",1,2),
  new Choice("Pessoas na barra","Ocultar o atalho de pessoas nas versões compatíveis.",@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\People","PeopleBand",2,"panels-top-left",0,2),
  new Choice("Chat na barra","Ocultar o atalho de conversa nas versões compatíveis.",@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced","TaskbarMn",2,"panels-top-left",0,2),
  new Choice("Ações sugeridas","Remover sugestões automáticas ao copiar dados.",@"Software\Microsoft\Windows\CurrentVersion\SmartActionPlatform\SmartClipboard","Disabled",2,"panels-top-left",1,2),
  new Choice("Previsão de texto","Desativar sugestões de palavras ao digitar.",@"Software\Microsoft\TabletTip\1.7","EnableTextPrediction",2,"shield-check",0,1),
  new Choice("Pesquisa online no Iniciar","Desativar integração com o Bing em versões compatíveis.",@"Software\Microsoft\Windows\CurrentVersion\Search","BingSearchEnabled",2,"shield-check",0,1),
  new Choice("Sugestões de pesquisa","Ocultar sugestões da caixa de pesquisa.",@"Software\Policies\Microsoft\Windows\Explorer","DisableSearchBoxSuggestions",2,"shield-check",1,1),
  new Choice("Alertas no bloqueio","Ocultar avisos de aplicativos na tela bloqueada.",@"Software\Policies\Microsoft\Windows\CurrentVersion\PushNotifications","NoToastApplicationNotificationOnLockScreen",2,"shield-check",1,1),
  new Choice("Avisos de aplicativos","Bloquear notificações rápidas. Você pode perder alertas importantes.",@"Software\Policies\Microsoft\Windows\CurrentVersion\PushNotifications","NoToastApplicationNotification",2,"panels-top-left",1,2),
  new Choice("Central de notificações","Ocultar a central nas versões compatíveis.",@"Software\Policies\Microsoft\Windows\Explorer","DisableNotificationCenter",2,"panels-top-left",1,2),
  new Choice("Tela cheia · compatibilidade","Desativar o comportamento de compatibilidade DXGI. Teste um jogo por vez.",@"System\GameConfigStore","GameDVR_DXGIHonorFSEWindowsCompatible",2,"gamepad-2",0,0),
  new Choice("Tela cheia · comportamento","Usar a política padrão de tela cheia. Compare antes e depois.",@"System\GameConfigStore","GameDVR_FSEBehavior",2,"gamepad-2",0,0),
  new Choice("Tela cheia · modo","Usar o modo padrão de tela cheia. O efeito depende do jogo.",@"System\GameConfigStore","GameDVR_FSEBehaviorMode",2,"gamepad-2",0,0),
  new Choice("Tela cheia · preferências","Usar o comportamento padrão do sistema para jogos em tela cheia.",@"System\GameConfigStore","GameDVR_HonorUserFSEBehaviorMode",2,"gamepad-2",0,0)};
 public static IEnumerable<int> Section(string name)=>Enumerable.Range(0,Items.Length).Where(i=>Items[i].Section==name);
 #if CHECK
 public static string Folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"VerticeCheck-"+Guid.NewGuid().ToString("N"),"Ajustes-v1");
#else
 public static string Folder=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Vertice","Ajustes-v1");
#endif
 static string FileOf(int i)=>Path.Combine(Folder,"a"+i+".bak");
 public static int Read(int i){
  try{var a=Items[i];if(a.Input)return InputOptions.Read(a);using(var k=Registry.CurrentUser.OpenSubKey(a.Path)){
   if(k==null)return -1;
   var x=k.GetValue(a.Name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
   if(x==null)return -1;
   return x is int v&&v>=0&&a.Valid(v)&&k.GetValueKind(a.Name)==RegistryValueKind.DWord?v:-2;
  }}catch{return -2;}
 }
 // Políticas da conta só aceitam gravação de administrador.
 internal static void WriteFor(string sid,int i,int v){
  var a=Items[i];if(a.Input||!Guarded(a)||!a.Valid(v))throw new InvalidDataException();
  using(var k=Registry.Users.CreateSubKey(sid+@"\"+a.Path)){if(v==-1)k.DeleteValue(a.Name,false);else k.SetValue(a.Name,v,RegistryValueKind.DWord);}
 }
 static bool Guarded(Choice a)=>a.Path.IndexOf(@"\Policies\",StringComparison.OrdinalIgnoreCase)>=0;
 static void Write(int i,int v){
  var a=Items[i];if(Guarded(a)&&!Ry.IsAdmin){
   using(var p=Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,Ry.Order("nat",Guid.NewGuid().ToString("N"),new[]{i+"¦"+v})){UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden})){p.WaitForExit(60000);}
   return;
  }if(a.Input){InputOptions.Write(a,v);return;}if(!a.Valid(v))throw new InvalidDataException();
  using(var k=v==-1?Registry.CurrentUser.OpenSubKey(a.Path,true):Registry.CurrentUser.CreateSubKey(a.Path)){
   if(k==null){if(v==-1)return;throw new IOException();}
   if(v==-1)k.DeleteValue(a.Name,false);else k.SetValue(a.Name,v,RegistryValueKind.DWord);
   k.Flush();
  }
 }
 static void CheckDir(){
  var dir=Directory.CreateDirectory(Folder);
  if(dir.Attributes.HasFlag(FileAttributes.ReparsePoint)||dir.Parent.Attributes.HasFlag(FileAttributes.ReparsePoint))throw new IOException();
 }

 static string Record(int i,int value){
  var a=Items[i];return "VTX2|"+a.Name+"|"+a.Goal+"|"+value;
 }
 internal static void SaveBackup(int i,int v){
  if(!Items[i].Valid(v)||Items[i].Goal==v)throw new InvalidDataException();
  CheckDir();
  string tmp=Path.Combine(Folder,Guid.NewGuid().ToString("N")+".pending");
  using(var file=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
   var bytes=Encoding.UTF8.GetBytes(Record(i,v));file.Write(bytes,0,bytes.Length);file.Flush(true);
  }
  try{File.Move(tmp,FileOf(i));}catch{try{File.Delete(tmp);}catch{}throw;}
 }
 public static int Backup(int i){
  var file=FileOf(i);if(!File.Exists(file))return -3;
  try{
   var f=new FileInfo(file);
   if(f.Length>128||f.Attributes.HasFlag(FileAttributes.ReparsePoint)||f.Directory.Attributes.HasFlag(FileAttributes.ReparsePoint)||f.Directory.Parent.Attributes.HasFlag(FileAttributes.ReparsePoint))return -2;
   string s=File.ReadAllText(file);
   var a=Items[i];for(int v=-1;v<=a.Limit;v++)
    if(a.Valid(v)&&v!=a.Goal&&(s==Record(i,v)||(i<6&&s=="VTX1|"+a.Name+"|"+v)))return v;
  }catch{}return -2;
 }
 internal static void Archive(int i){CheckDir();File.Move(FileOf(i),Path.Combine(Folder,"restaurado-"+i+"-"+Guid.NewGuid().ToString("N")+".bak"));}
 public static Engine Live()=>new Engine(Read,Write,Backup,SaveBackup,Archive);
 readonly Func<int,int> read,backup;
 readonly Action<int,int> write,save;
 readonly Action<int> archive;
 public Engine(Func<int,int> r,Action<int,int> w,Func<int,int> b,Action<int,int> s,Action<int> a){read=r;write=w;backup=b;save=s;archive=a;}
 public bool Apply(int i,int before){
  if(i<0||i>=Items.Length||!Items[i].Valid(before))return false;
  try{
   int goal=Items[i].Goal;
   if(goal==before||read(i)!=before||backup(i)!=-3)return false;
   save(i,before);
   if(backup(i)!=before||read(i)!=before)return false;
   try{write(i,goal);if(read(i)==goal)return true;}catch{}
   // Nada mudou: arquiva a cópia para o item não ficar travado em novas tentativas.
   if(read(i)==before)archive(i);
   return false;
  }catch{return false;}
 }
 public bool Undo(int i,int? expected=null){
  if(i<0||i>=Items.Length)return false;
  try{
   int old=backup(i);
   if(!Items[i].Valid(old)||(expected.HasValue&&old!=expected.Value)||old==Items[i].Goal||read(i)!=Items[i].Goal)return false;
   write(i,old);if(read(i)!=old)return false;archive(i);return true;
  }catch{return false;}
 }
 // Liga pelo valor atual. Uma cópia antiga que não corresponde mais ao Windows é arquivada, não apagada.
 public bool TurnOn(int i){
  if(i<0||i>=Items.Length)return false;int v=read(i);if(v==Items[i].Goal)return true;if(!Items[i].Valid(v))return false;
  try{if(backup(i)!=-3)archive(i);}catch{return false;}return Apply(i,v);
 }
 // Desliga pela cópia. Se o item já estava ligado antes do Vértice, volta ao padrão do Windows.
 public bool TurnOff(int i){
  if(i<0||i>=Items.Length)return false;if(read(i)!=Items[i].Goal)return true;if(backup(i)>=-1)return Undo(i);
  if(Items[i].Input)return false;try{write(i,-1);return read(i)==-1;}catch{return false;}
 }
 public bool ArchiveIfUnchanged(int i){
  try{var prior=backup(i);if(prior< -1||read(i)!=prior)return false;archive(i);return true;}catch{return false;}
 }
}
sealed class Meter:IDisposable{
 readonly GpuProbe gpu=new GpuProbe();public volatile bool Capture;
 long[] cpu;long received=-1,sent=-1;double last;
 readonly Stopwatch watch=Stopwatch.StartNew();
 public static double CpuUse(long[] from,long[] to){
  if(from==null||to==null||to[1]<=from[1]||to[0]<from[0])return -1;
  return Math.Min(100,Math.Max(0,100.0*(1-(to[0]-from[0])/(double)(to[1]-from[1]))));
 }
 public static double Rate(long now,long prev,double dt)=>prev<0||now<prev||dt<=0?-1:(now-prev)/dt;
 [DllImport("pdh.dll",CharSet=CharSet.Unicode)]static extern uint PdhOpenQueryW(string src,IntPtr data,out IntPtr query);
 [DllImport("pdh.dll",CharSet=CharSet.Unicode)]static extern uint PdhAddEnglishCounterW(IntPtr q,string path,IntPtr data,out IntPtr counter);
 [DllImport("pdh.dll")]static extern uint PdhCollectQueryData(IntPtr q);
 [DllImport("pdh.dll")]static extern uint PdhGetFormattedCounterValue(IntPtr c,uint flags,IntPtr type,out Counter result);
 [DllImport("pdh.dll")]static extern uint PdhCloseQuery(IntPtr q);
 [StructLayout(LayoutKind.Explicit)]struct Counter{[FieldOffset(0)]public uint status;[FieldOffset(8)]public double val;}
 IntPtr query,idle,pace;bool tried;double baseMhz=-1;
 // Frequência real: a base do Registro vezes o desempenho atual informado pelo Windows.
 public double Clock{get;private set;}=-1;
 void Pace(){
  try{
   if(baseMhz<0)using(var k=Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))baseMhz=Convert.ToDouble(k?.GetValue("~MHz")??0);
   Counter c;Clock=pace!=IntPtr.Zero&&baseMhz>0&&PdhGetFormattedCounterValue(pace,512,IntPtr.Zero,out c)==0&&c.status<=1&&c.val>0?baseMhz*c.val/100:-1;
  }catch{Clock=-1;}
 }
 double Disk(){
  try{
   if(!tried){tried=true;if(PdhOpenQueryW(null,IntPtr.Zero,out query)!=0)return -1;
    if(PdhAddEnglishCounterW(query,@"\PhysicalDisk(_Total)\% Idle Time",IntPtr.Zero,out idle)!=0)return -1;PdhAddEnglishCounterW(query,@"\Processor Information(_Total)\% Processor Performance",IntPtr.Zero,out pace);}
   if(idle==IntPtr.Zero||PdhCollectQueryData(query)!=0)return -1;
   Pace();Counter c;if(PdhGetFormattedCounterValue(idle,512,IntPtr.Zero,out c)!=0||c.status>1||double.IsNaN(c.val))return -1;
   return Math.Min(100,Math.Max(0,100-c.val));
  }catch{return -1;}
 }
 public void Dispose(){lock(this){gpu.Dispose();if(query!=IntPtr.Zero){PdhCloseQuery(query);query=IntPtr.Zero;idle=pace=IntPtr.Zero;}}}
 public double[] Read(){lock(this){
  var c=SystemData.Cpu();var u=CpuUse(cpu,c);cpu=c;
  var m=SystemData.Ram();long rx=-1,tx=-1;
  try{foreach(var n in NetworkInterface.GetAllNetworkInterfaces()){
   if(n.OperationalStatus!=OperationalStatus.Up||!(n.NetworkInterfaceType==NetworkInterfaceType.Ethernet||n.NetworkInterfaceType==NetworkInterfaceType.Wireless80211))continue;
   var io=n.GetIPStatistics();rx=Math.Max(0,rx)+io.BytesReceived;tx=Math.Max(0,tx)+io.BytesSent;
  }}catch{rx=tx=-1;}
  var t=watch.Elapsed.TotalSeconds;double down=Rate(rx,received,t-last),up=Rate(tx,sent,t-last);last=t;received=rx;sent=tx;
  return new[]{u,m[1]>0?100*m[0]/m[1]:-1,Disk(),down<0?-1:down*8/1e6,m[0],m[1],up<0?-1:up*8/1e6,Capture?gpu.Sample():-1};
 }}
}
sealed class Snapshot {
 public string[] apps,processes,running,stopped,startup;
 public Dictionary<string,string> versions;
 public string subtitle="",inventory="",space="";public double used=-1;
 public static string[] ListRegistry(bool startup){
  var bag=new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
  bool success=false;
  foreach(var root in new[]{Registry.LocalMachine,Registry.CurrentUser})foreach(string prefix in new[]{@"SOFTWARE\",@"SOFTWARE\WOW6432Node\"}){
   try{using(var k=root.OpenSubKey(prefix+@"Microsoft\Windows\CurrentVersion\"+(startup?"Run":"Uninstall"))){
    if(k==null)continue;
    if(startup){foreach(var name in k.GetValueNames())if(name!="")bag.Add(name);}
    else foreach(var name in k.GetSubKeyNames())try{using(var a=k.OpenSubKey(name)){
     if(a?.GetValue("DisplayName") is string display&&!string.IsNullOrWhiteSpace(display)&&!Equals(a.GetValue("SystemComponent"),1))bag.Add(display.Trim());
    }}catch{}
    success=true;
   }}catch{}
  }return success?bag.OrderBy(x=>x).ToArray():null;
 }
 public static Snapshot Get(){
  var result=new Snapshot();
  try{result.inventory=SystemData.Inventory();var lines=result.inventory.Split('\n');string gpu=lines[4],processor=lines[1].Replace(" with Radeon Graphics","").Trim();
   var version=Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion","CurrentBuildNumber","") as string;
   int build;result.subtitle=processor+"   ·   "+gpu+"   ·   "+(int.TryParse(version,out build)?(build>=22000?"Windows 11":"Windows 10")+" ("+version+")":"Windows");
  }catch{result.subtitle="Computador local";}
  try{var d=new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));result.used=100.0*(1-d.AvailableFreeSpace/(double)d.TotalSize);result.space=Logic.F(d.AvailableFreeSpace/1073741824.0," GB livres");}catch{}
  result.apps=ListRegistry(false);result.versions=Setup.InstalledVersions();result.startup=ListRegistry(true);
  try{var list=new List<string>();foreach(var p in Process.GetProcesses())using(p){try{list.Add(p.ProcessName+"    ·    PID "+p.Id);}catch{}}result.processes=list.OrderBy(x=>x).ToArray();}catch{}
  try{var on=new List<string>();var off=new List<string>();foreach(var svc in System.ServiceProcess.ServiceController.GetServices())using(svc){try{var status=svc.Status;if(status==System.ServiceProcess.ServiceControllerStatus.Running)on.Add(svc.DisplayName);else if(status==System.ServiceProcess.ServiceControllerStatus.Stopped)off.Add(svc.DisplayName);}catch{}}
   result.running=on.OrderBy(x=>x).ToArray();result.stopped=off.OrderBy(x=>x).ToArray();
  }catch{}
  return result;
 }
}


enum InstallState {Pending,Running,Installed,Present,Failed,Cancelled,Restart,Blocked,Interrupted}
sealed class Package{
 public readonly string Name,Key,Hash,Args;
 public bool Web=>Key.StartsWith("https://",StringComparison.Ordinal);
 public bool Local=>Hash!=null;
 public bool Wing=>!Web&&!Local;
 public bool Legacy=>Local&&!Key.Contains("_v14.");
 public Package(string name,string key,string hash=null,string args=null){
  Name=name;Key=key;Hash=hash;
  Args=Wing?"install --exact --id "+key+" --source winget --silent --no-upgrade --disable-interactivity --accept-package-agreements --accept-source-agreements":args;
 }
 public string Match(IEnumerable<string> list){
  if(list==null)return null;
  string prefix=Name;
  if(Wing&&Key=="Python.Python.3.15")prefix="Python 3.15";
  if(Key=="Microsoft.PowerToys"&&list.Any(x=>x.StartsWith("Microsoft PowerToys",StringComparison.OrdinalIgnoreCase)))prefix="Microsoft PowerToys";
  if(Key=="REALiX.HWiNFO"&&list.Any(x=>x.StartsWith("HWiNFO64",StringComparison.OrdinalIgnoreCase)))prefix="HWiNFO64";
  if(Key=="VideoLAN.VLC")prefix="VLC media player";
  if(Web||Local)return null;
  return list.FirstOrDefault(x=>x.Equals(prefix,StringComparison.OrdinalIgnoreCase)||x.StartsWith(prefix+" (",StringComparison.OrdinalIgnoreCase)||x.StartsWith(prefix+" ",StringComparison.OrdinalIgnoreCase)&&x.Length>prefix.Length+1&&char.IsDigit(x[prefix.Length+1]));
 }
}
sealed class Job{
 public readonly Package Item;
 public bool Manufacturer;
 public int Code;
 public InstallState State;
 public Job(Package p){Item=p;}
 public bool Done=>State==InstallState.Installed||State==InstallState.Present;
 public string Status{
  get{
   switch(State){
    case InstallState.Running:return "Em andamento";
    case InstallState.Installed:return "Instalado";
    case InstallState.Present:return "Já instalado";
    case InstallState.Restart:return "Reinicie para confirmar";
    case InstallState.Cancelled:return "Cancelado · aguarda nova tentativa";
    case InstallState.Blocked:return "Reinicie antes de repetir";
    case InstallState.Interrupted:return "Interrompido · confira antes de repetir";
    case InstallState.Failed:return Setup.Error(Code);
    default:return "Aguardando";
   }
  }
 }
}
sealed class Plan{
 public readonly List<Job> Jobs=new List<Job>();
 public int Done=>Jobs.Count(j=>j.Done);
 public bool Complete=>Jobs.Count>0&&Done==Jobs.Count;
 public static Plan Create(IEnumerable<Package> items){
  var plan=new Plan();
  foreach(var p in items.Distinct().OrderByDescending(x=>x.Local)){
   if(p.Web||Setup.Find(p.Key)!=p)throw new InvalidDataException();
   plan.Jobs.Add(new Job(p));
  }
  if(plan.Jobs.Count==0)throw new InvalidDataException();return plan;
 }
 public void Run(Func<Job,int> execute,Func<bool> pause,Action checkpoint){
  foreach(var j in Jobs){
   if(j.Done)continue;
   if(pause())break;
   j.State=InstallState.Running;j.Code=0;checkpoint();
   try{j.Code=execute(j);j.State=Setup.Outcome(j.Code);}
   catch(System.ComponentModel.Win32Exception e){j.Code=e.NativeErrorCode;j.State=j.Code==1223?InstallState.Cancelled:InstallState.Failed;}
   catch{j.Code=Setup.CannotStart;j.State=InstallState.Failed;}
   checkpoint();
   // Pedir reinício não impede os próximos. Só paramos se o PC já está reiniciando, sem espaço ou se a pessoa recusou.
   if(j.State==InstallState.Cancelled||j.State==InstallState.Blocked||j.Code==1641||j.Code==unchecked((int)0x8A15010B)||j.Code==112)break;
  }
 }
 public string Encode()=>"VTX5\n"+string.Join("\n",Jobs.Select(j=>j.Item.Key+"|"+(int)j.State+"|"+j.Code.ToString(CultureInfo.InvariantCulture)+"|"+(j.Manufacturer?"1":"0")));
 public static Plan Decode(string data){
  if(string.IsNullOrWhiteSpace(data)||data.Length>8192)throw new InvalidDataException();
  var lines=data.Replace("\r\n","\n").Split('\n');
  if(lines.Length<2||(lines[0]!="VTX4"&&lines[0]!="VTX5")||lines.Length>Setup.All.Length+1)throw new InvalidDataException();
  var p=new Plan();var seen=new HashSet<string>();
  foreach(var line in lines.Skip(1)){
   var a=line.Split('|');int state,code;
   var item=Setup.Find(a[0]);
   if(item==null||item.Web||!seen.Add(item.Key)||a.Length!=(lines[0]=="VTX4"?3:4)||(a.Length==4&&a[3]!="1"&&a[3]!="0")||!int.TryParse(a[1],out state)||!Enum.IsDefined(typeof(InstallState),state)||!int.TryParse(a[2],NumberStyles.Integer,CultureInfo.InvariantCulture,out code))throw new InvalidDataException();
   var job=new Job(item){State=(InstallState)state,Code=code,Manufacturer=a.Length==4&&a[3]=="1"};
   if((job.Done||job.State==InstallState.Restart)&&Setup.Outcome(code)!=job.State)throw new InvalidDataException();
   if(lines[0]=="VTX4"&&job.Done){job.State=InstallState.Failed;job.Code=Recovery23.NotVerified;}
   if(job.State==InstallState.Running)job.State=InstallState.Interrupted;
   p.Jobs.Add(job);
  }return p;
 }
 public static Plan Load(string path){
  if(!File.Exists(path))return null;
  var info=new FileInfo(path);
  if(info.Length>8192||info.Attributes.HasFlag(FileAttributes.ReparsePoint))throw new InvalidDataException();
  return Decode(File.ReadAllText(path));
 }
 public static void Save(string path,string data){
  var dir=Directory.CreateDirectory(Path.GetDirectoryName(path));if(dir.Attributes.HasFlag(FileAttributes.ReparsePoint)||dir.Parent.Attributes.HasFlag(FileAttributes.ReparsePoint))throw new IOException();
  var temp=Path.Combine(dir.FullName,Guid.NewGuid().ToString("N")+".tmp");
  using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
   byte[] bytes=Encoding.UTF8.GetBytes(data);f.Write(bytes,0,bytes.Length);f.Flush(true);
  }
  if(File.Exists(path)){if(File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))throw new IOException();File.Replace(temp,path,null);}else File.Move(temp,path);
 }
}

sealed class RestoreSession {
 [StructLayout(LayoutKind.Sequential,Pack=1,CharSet=CharSet.Unicode)]
 struct Spec{public uint Event,Kind;public long Sequence;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)]public string Name;}
 [StructLayout(LayoutKind.Sequential,Pack=1)]
 struct Result{public uint Status;public long Sequence;}
 [DllImport("srclient.dll",ExactSpelling=true)]
 [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
 static extern bool SRSetRestorePointW(ref Spec spec,out Result result);
 public long Number{get;private set;}
 public void Begin(string title="Vértice "+Build.Version+" · Instalação de aplicativos"){
  try{var s=new Spec{Event=100,Kind=0,Name=title};
   Result r;if(SRSetRestorePointW(ref s,out r)&&r.Status==0&&r.Sequence>0)Number=r.Sequence;
  }catch{}
 }
 public bool End(){
  if(Number==0)return true;
  try{var s=new Spec{Event=101,Kind=0,Sequence=Number,Name=""};Result r;return SRSetRestorePointW(ref s,out r)&&r.Status==0;}catch{return false;}
 }
}

static class Setup{
 public static bool Covers(Package p,string title,string version){
  if(!p.Local||string.IsNullOrWhiteSpace(title)||!title.StartsWith("Microsoft Visual C++",StringComparison.OrdinalIgnoreCase))return false;
  string text=title.ToLowerInvariant();string arch=p.Key.Contains("x64")?"x64":"x86";
  string token=p.Legacy?p.Key.Substring(8,4):"v14";Version have,need;
  // O pacote 2005 de 32 bits aparece no Windows sem "x86" no nome.
  bool same=text.Contains(arch)||token=="2005"&&arch=="x86"&&!text.Contains("x64")&&!text.Contains("ia64");
  if(text.Contains("arm64")||!same||!text.Contains("redistributable"))return false;
  if(p.Legacy&&!text.Contains(token))return false;
  switch(token){
   case "2005":need=new Version(8,0,61000);break;
   case "v14":need=new Version(14,51,36247);break;
   case "2013":need=new Version(12,0,40664);break;
   case "2012":need=new Version(11,0,61030);break;
   case "2010":need=new Version(10,0,40219);break;
   case "2008":need=new Version(9,0,30729,5677);break;
   default:return false;
  }
  return Version.TryParse(version,out have)&&have.Major==need.Major&&have>=need;
 }
 public static Dictionary<string,string> InstalledVersions(){
  var data=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  foreach(var root in new[]{Registry.LocalMachine,Registry.CurrentUser})foreach(var prefix in new[]{@"SOFTWARE\",@"SOFTWARE\WOW6432Node\"}){
   try{using(var k=root.OpenSubKey(prefix+@"Microsoft\Windows\CurrentVersion\Uninstall")){
    if(k==null)continue;
    foreach(var id in k.GetSubKeyNames())try{using(var a=k.OpenSubKey(id)){
     var title=a?.GetValue("DisplayName",null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
     var ver=a?.GetValue("DisplayVersion",null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
     if(!string.IsNullOrWhiteSpace(title)&&!string.IsNullOrWhiteSpace(ver)&&ver.Length<=60&&!ver.Any(char.IsControl))data[title.Trim()]=ver;
    }}catch{}
   }}catch{}
  }
  return data;
 }
 public static bool LocalPresent(Package item,Dictionary<string,string> inventory){
  return item.Local&&(V14Present(item)||inventory!=null&&inventory.Any(e=>Covers(item,e.Key,e.Value)));
 }

 public const int CannotStart=-9001,InvalidPackage=-9002,NoWing=-9003,NoFolder=-9004,Missing=-9005;
 public const string FolderName="Visual-C-Runtimes-All-in-One-Jun-2026";
 public static string Root=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Vertice","Instalacoes");
 public static string Journal=>Path.Combine(Root,"fila.vtxq");
 public static string WingPath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Microsoft","WindowsApps","winget.exe");
 public static string DefaultFolder(){
  string home=AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'),up=Path.GetDirectoryName(home)??home;
  var dirs=new[]{Path.Combine(home,FolderName),Path.Combine(up,FolderName),Path.Combine(up,"Pós formatação",FolderName),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads",FolderName)};
  return ChooseFolder(dirs,Directory.Exists,File.Exists);
 }
 internal static string ChooseFolder(string[] dirs,Func<string,bool> folder,Func<string,bool> file){
  return dirs.Where(folder).OrderByDescending(dir=>All.Count(p=>p.Local&&file(Path.Combine(dir,p.Key)))).FirstOrDefault()??dirs[1];
 }
 public static readonly Package[] All={
  new Package("Visual C++ v14 · x64","vcredist_v14.x64.exe","843068991DAAA1F73AD9F6239BCE4D0F6A07A51F18C37EA2A867E9BECA71295C","/passive /norestart"),
  new Package("Visual C++ v14 · x86","vcredist_v14.x86.exe","F0BAB33A302B3CDB2E11113760D016F54FD3D2632C65BA7834FAC4F0ABD7F1A3","/passive /norestart"),
  new Package("Visual C++ 2005 · x64","vcredist2005_x64.exe","0551A61C85B718E1FA015B0C3E3F4C4EEA0637055536C00E7969286B4FA663E0","/q"),
  new Package("Visual C++ 2005 · x86","vcredist2005_x86.exe","4EE4DA0FE62D5FA1B5E80C6E6D88A4A2F8B3B140C35DA51053D0D7B72A381D29","/q"),
  new Package("Visual C++ 2008 · x64","vcredist2008_x64.exe","B811F2C047A3E828517C234BD4AA4883E1EC591D88FAD21289AE68A6915A6665","/qb"),
  new Package("Visual C++ 2008 · x86","vcredist2008_x86.exe","6B3E4C51C6C0E5F68C8A72B497445AF3DBF976394CBB62AA23569065C28DEEB6","/qb"),
  new Package("Visual C++ 2010 · x64","vcredist2010_x64.exe","CC7EC044218C72A9A15FCA2363BAED8FC51095EE3B2A7593476771F9EBA3D223","/passive /norestart"),
  new Package("Visual C++ 2010 · x86","vcredist2010_x86.exe","67313B3D1BC86E83091E8DE22981F14968F1A7FB12EB7AD467754C40CD94CC3D","/passive /norestart"),
  new Package("Visual C++ 2012 · x64","vcredist2012_x64.exe","681BE3E5BA9FD3DA02C09D7E565ADFA078640ED66A0D58583EFAD2C1E3CC4064","/passive /norestart"),
  new Package("Visual C++ 2012 · x86","vcredist2012_x86.exe","B924AD8062EAF4E70437C8BE50FA612162795FF0839479546CE907FFA8D6E386","/passive /norestart"),
  new Package("Visual C++ 2013 · x64","vcredist2013_x64.exe","A4BBA7701E355AE29C403431F871A537897C363E215CAFE706615E270984F17C","/passive /norestart"),
  new Package("Visual C++ 2013 · x86","vcredist2013_x86.exe","53B605D1100AB0A88B867447BBF9274B5938125024BA01F5105A9E178A3DCDBD","/passive /norestart"),
  new Package("Brave","Brave.Brave"),
  new Package("Discord","Discord.Discord"),
  new Package("ChatGPT","OpenAI.ChatGPT"),
  new Package("Steam","Valve.Steam"),
  new Package("Epic Games Launcher","EpicGames.EpicGamesLauncher"),
  new Package("Blitz","Blitz.Blitz"),
  new Package("FxSound","FxSound.FxSound"),
  new Package("VLC","VideoLAN.VLC"),
  new Package("Lively Wallpaper","rocksdanister.LivelyWallpaper"),
  new Package("Revo Uninstaller","RevoUninstaller.RevoUninstaller"),
  new Package("qBittorrent","qBittorrent.qBittorrent"),
  new Package("WinRAR","RARLab.WinRAR"),
  new Package("WizTree","AntibodySoftware.WizTree"),
  new Package("SumatraPDF","SumatraPDF.SumatraPDF"),
  new Package("Notepad++","Notepad++.Notepad++"),
  new Package("Python 3.15","Python.Python.3.15"),
#if FINAL
  new Package("PowerToys","Microsoft.PowerToys"),
  new Package("Files","FilesCommunity.Files"),
  new Package("CapFrameX","CXWorld.CapFrameX"),
  new Package("CrystalDiskInfo","CrystalDewWorld.CrystalDiskInfo"),
  new Package("Libre Hardware Monitor","LibreHardwareMonitor.LibreHardwareMonitor"),
  new Package("HWiNFO","REALiX.HWiNFO"),
  new Package("CPU-Z","CPUID.CPU-Z"),
  new Package("GPU-Z","TechPowerUp.GPU-Z"),
  new Package("LatencyMon","Resplendence.LatencyMon"),
  new Package("PresentMon","Intel.PresentMon"),
  new Package("Ludusavi","mtkennerly.ludusavi"),
  new Package("BCUninstaller","Klocman.BulkCrapUninstaller"),
  new Package("7-Zip","7zip.7zip"),
  new Package("ISLC","Wagnardsoft.ISLC"),
  new Package("OCCT","OCBase.OCCT.Personal"),
  new Package("CrystalDiskMark","CrystalDewWorld.CrystalDiskMark"),
  new Package("smartmontools","smartmontools.smartmontools"),
#endif
  new Package("AMD Ryzen Master","https://www.amd.com/en/products/software/ryzen-master.html"),
  new Package("OP.GG","https://op.gg/desktop/pt/downloads"),
  new Package("Driver de vídeo NVIDIA","https://www.nvidia.com/pt-br/drivers/"),
  new Package("Driver de vídeo AMD","https://www.amd.com/en/support/download/drivers.html"),
  new Package("Driver de vídeo Intel","https://www.intel.com/content/www/us/en/support/detect.html")
 };
 public static Package Find(string id)=>All.FirstOrDefault(x=>x.Key==id);
 public static InstallState Outcome(int code){
  switch(unchecked((uint)code)){
   case 0:return InstallState.Installed;
   case 0x8A150061:case 0x8A15010D:return InstallState.Present;
   case 3010:case 1641:case 0x8A150109:case 0x8A15010B:return InstallState.Restart;
   case 0x8A15010A:return InstallState.Blocked;
   case 1223:case 1602:case 0x8A15010C:return InstallState.Cancelled;
   default:return InstallState.Failed;
  }
 }
 public static string Error(int code){
  switch(code){
   case CannotStart:return "Não foi possível iniciar o instalador";
   case Recovery23.NotVerified:return "Sem confirmação no Windows";
   case InvalidPackage:return "Arquivo ou assinatura inválida";
   case Missing:return "Instalador local ausente";
   case NoFolder:return "Selecione a pasta do Visual C++";
   case NoWing:return "WinGet indisponível · confira o Instalador de Aplicativo";
   case 5:return "Acesso negado";
   case 1603:return "Falha do instalador (1603)";
   case 1618:return "Outra instalação em andamento";
   case 1638:return "Outra versão encontrada (1638) · confira a versão";
   case 112:case unchecked((int)0x8A150105):return "Espaço insuficiente";
   case unchecked((int)0x8A150011):return "Integridade recusada pelo WinGet";
   case unchecked((int)0x8A150107):case unchecked((int)0x8A150008):return "Falha de rede ou download";
   case unchecked((int)0x8A15000F):return "Catálogo WinGet indisponível";
   case unchecked((int)0x8A150014):return "Pacote ausente no catálogo";
   default:return "Falha · 0x"+code.ToString("X8");
  }
 }
 public static int Percent(string input){
  if(input==null||input.Length>2048)return -1;
  var m=System.Text.RegularExpressions.Regex.Match(input,@"(?<![\d.])(\d{1,3})\s*%");
  if(m.Success){int v=int.Parse(m.Groups[1].Value,CultureInfo.InvariantCulture);return v<=100?v:-1;}
  m=System.Text.RegularExpressions.Regex.Match(input,@"(\d{1,9}(?:[.,]\d{1,3})?)\s*(KB|MB|GB|KiB|MiB|GiB)\s*/\s*(\d{1,9}(?:[.,]\d{1,3})?)\s*\2\b");
  if(!m.Success)return -1;
  double n=double.Parse(m.Groups[1].Value.Replace(',','.'),CultureInfo.InvariantCulture);
  double d=double.Parse(m.Groups[3].Value.Replace(',','.'),CultureInfo.InvariantCulture);
  return d>0&&n<=d?(int)(100*n/d):-1;
 }

 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct FileSpec{public uint size;[MarshalAs(UnmanagedType.LPWStr)]public string path;public IntPtr handle,subject;}
 [StructLayout(LayoutKind.Sequential)]
 struct TrustData{
  public uint size;public IntPtr callback,client;public uint ui,revocation,choice;public IntPtr file;public uint state;public IntPtr stateData,url;public uint flags,context;public IntPtr signature;
 }
 [DllImport("wintrust.dll",ExactSpelling=true)]static extern int WinVerifyTrust(IntPtr window,ref Guid action,ref TrustData data);
 public static bool Authenticode(string path,bool online=false){
  var file=new FileSpec{size=(uint)Marshal.SizeOf(typeof(FileSpec)),path=path};
  IntPtr ptr=Marshal.AllocHGlobal((int)file.size);
  try{
   Marshal.StructureToPtr(file,ptr,false);
   var trust=new TrustData{size=(uint)Marshal.SizeOf(typeof(TrustData)),ui=2,choice=1,file=ptr,flags=online?0x80u:0x1000u};
   var id=new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
   return WinVerifyTrust(new IntPtr(-1),ref id,ref trust)==0;
  }finally{Marshal.DestroyStructure(ptr,typeof(FileSpec));Marshal.FreeHGlobal(ptr);}
 }
 public static bool ValidFile(Package p,string file){
  try{
   if(p==null||!p.Local||Find(p.Key)!=p||!File.Exists(file)||File.GetAttributes(file).HasFlag(FileAttributes.ReparsePoint))return false;
   using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
    if(stream.Length>32000000)return false;
    using(var sha=System.Security.Cryptography.SHA256.Create())if(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","")!=p.Hash)return false;
    return Authenticode(file);
   }
  }catch{return false;}
 }
 public static bool V14Present(Package p){
  if(!p.Local||p.Legacy)return false;
  string arch=p.Key.Contains("x64")?"x64":"x86";
  foreach(RegistryView view in new[]{RegistryView.Registry32,RegistryView.Registry64})try{
   using(var baseKey=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,view))
   using(var k=baseKey.OpenSubKey(@"SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\"+arch)){
    Version ver;
    if(Equals(k?.GetValue("Installed"),1)&&Version.TryParse((k.GetValue("Version") as string??"").TrimStart('v','V'),out ver)&&ver>=new Version("14.51.36247.0"))return true;
   }
  }catch{}
  return false;
 }
 static int RunLocal(Package p,string folder,Action<string> notify){
  notify("Verificando arquivo e assinatura da Microsoft…");
  if(LocalPresent(p,InstalledVersions()))return unchecked((int)0x8A150061);
  if(string.IsNullOrEmpty(folder)||!Directory.Exists(folder)||new Uri(folder).IsUnc||new DriveInfo(Path.GetPathRoot(folder)).DriveType==DriveType.Network)return NoFolder;
  string source=Path.Combine(folder,p.Key);
  if(!File.Exists(source))return Missing;
  if(!ValidFile(p,source))return InvalidPackage;
  string temp=Path.Combine(Root,"vc-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(temp);
  string file=Path.Combine(temp,p.Key);
  try{
   File.Copy(source,file,false);
   using(var guard=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
    if(!ValidFile(p,file))return InvalidPackage;
    notify("Aguardando o instalador da Microsoft ou a confirmação do Windows…");
    using(var proc=Process.Start(new ProcessStartInfo(file,p.Args){UseShellExecute=true,WorkingDirectory=temp,Verb="runas"})){
     if(proc==null)return CannotStart;
     proc.WaitForExit();return proc.ExitCode;
    }
   }
  }finally{try{File.Delete(file);Directory.Delete(temp);}catch{}}
 }
 internal static ProcessStartInfo WingInfo(string args){
  return new ProcessStartInfo(WingPath,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=Environment.SystemDirectory};
 }
 public static string VersionInfo(){
  try{
   var f=new FileInfo(WingPath);
   if(!f.Exists||!f.Attributes.HasFlag(FileAttributes.ReparsePoint))return "";
   using(var p=Process.Start(WingInfo("--version"))){
    if(p==null)return "";var read=p.StandardOutput.ReadToEndAsync();var err=p.StandardError.ReadToEndAsync();if(!p.WaitForExit(10000)){try{p.Kill();}catch{}return "";}if(p.ExitCode!=0||!Task.WaitAll(new Task[]{read,err},1200))return "";
    string v=read.Result.Trim();
    return System.Text.RegularExpressions.Regex.IsMatch(v,@"^v?\d+\.\d+[\w.\-]{0,32}$")?v:"";
   }
  }catch{return "";}
 }
 public static int Execute(Job job,string folder,Action<string> notify){
  var p=job.Item;
  if(p.Web||Find(p.Key)!=p)throw new InvalidDataException();
  if(p.Local)return RunLocal(p,folder,notify);
  if(VersionInfo()=="")return NoWing;
  notify("WinGet · consultando, baixando e instalando…");
  using(var proc=new Process{StartInfo=WingInfo(p.Args)}){
   int previous=-1;
   proc.OutputDataReceived+=(s,e)=>{
    if(e.Data==null)return;
    int pct=Percent(e.Data);
    if(pct>=0&&pct!=previous){previous=pct;notify(pct==100?"WinGet · concluindo a etapa…":"WinGet · etapa atual "+pct+"%");}
   };
   proc.ErrorDataReceived+=(s,e)=>{};
   if(!proc.Start())return CannotStart;
   proc.BeginErrorReadLine();proc.BeginOutputReadLine();
   proc.WaitForExit();return proc.ExitCode;
  }
 }
 public static string FreeSpace(){
  try{var d=new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));return Logic.F(d.AvailableFreeSpace/1073741824d," GB livres");}catch{return "Espaço desconhecido";}
 }
}


sealed class Transfer {
 public readonly HashSet<Package> Apps=new HashSet<Package>();
 public readonly HashSet<int> Options=new HashSet<int>();
 public const string Header="VTX-PC-1";
 public string Encode(){
  if(Apps.Count+Options.Count==0||Apps.Any(a=>a.Web||Setup.Find(a.Key)!=a)||Options.Any(i=>i<0||i>=Engine.Items.Length))throw new InvalidDataException();
  return string.Join("\n",new[]{Header}.Concat(Apps.OrderBy(a=>a.Key,StringComparer.Ordinal).Select(a=>"A|"+a.Key)).Concat(Options.OrderBy(i=>i).Select(i=>"T|"+Engine.Items[i].Name)));
 }
 public static Transfer Decode(string text){
  if(string.IsNullOrEmpty(text)||text.Length>16384)throw new InvalidDataException();
  var lines=text.Replace("\r\n","\n").Split('\n');
  if(lines[0]!=Header||lines.Length<2||lines.Length>1+Setup.All.Length+Engine.Items.Length)throw new InvalidDataException();
  var kit=new Transfer();
  foreach(var line in lines.Skip(1)){
   if(line.StartsWith("A|",StringComparison.Ordinal)){
    var app=Setup.Find(line.Substring(2));if(app==null||app.Web||!kit.Apps.Add(app))throw new InvalidDataException();
   }else if(line.StartsWith("T|",StringComparison.Ordinal)){
    int i=Array.FindIndex(Engine.Items,a=>a.Name==line.Substring(2));if(i<0||!kit.Options.Add(i))throw new InvalidDataException();
   }else throw new InvalidDataException();
  }return kit;
 }
 static void CheckPath(string path){
  Saves.CheckLocation(path);
  if(!Path.IsPathRooted(path)||new Uri(path).IsUnc||new DriveInfo(Path.GetPathRoot(path)).DriveType==DriveType.Network||!path.EndsWith(".vtxpc",StringComparison.OrdinalIgnoreCase)||path.IndexOf(':',2)>=0)throw new InvalidDataException();
 }
 public static void SaveNew(string path,string text){
  CheckPath(path);var content=Encoding.UTF8.GetBytes(Decode(text).Encode());
  using(var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){stream.Write(content,0,content.Length);stream.Flush(true);}
 }
 public static Transfer Read(string path){
  CheckPath(path);if(File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))throw new InvalidDataException();
  using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
   if(f.Length>16384)throw new InvalidDataException();
   using(var reader=new StreamReader(f,new UTF8Encoding(false,true),false))return Decode(reader.ReadToEnd());
  }
 }
}

// 2.3 • Fontes declaradas na compilação. Um perfil nunca fornece URL ou argumentos.
static class Recovery23 {
 internal const string Store="https://apps.microsoft.com/detail/9nblggh4nns1";
 internal static readonly Dictionary<string,string> Sources=new Dictionary<string,string>(StringComparer.Ordinal){
  {"Brave.Brave","https://brave.com/download/"},
  {"Discord.Discord","https://discord.com/download"},
  {"OpenAI.ChatGPT","https://chatgpt.com/download/"},
  {"Valve.Steam","https://store.steampowered.com/about/"},
  {"EpicGames.EpicGamesLauncher","https://store.epicgames.com/download"},
  {"Blitz.Blitz","https://blitz.gg/download"},
  {"FxSound.FxSound","https://www.fxsound.com/download"},
  {"VideoLAN.VLC","https://www.videolan.org/vlc/download-windows.html"},
  {"rocksdanister.LivelyWallpaper","https://www.rocksdanister.com/lively/"},
  {"RevoUninstaller.RevoUninstaller","https://www.revouninstaller.com/revo-uninstaller-free-download/"},
  {"qBittorrent.qBittorrent","https://www.qbittorrent.org/download"},
  {"RARLab.WinRAR","https://www.rarlab.com/download.htm"},
  {"AntibodySoftware.WizTree","https://diskanalyzer.com/download"},
  {"SumatraPDF.SumatraPDF","https://www.sumatrapdfreader.org/download-free-pdf-viewer"},
  {"Notepad++.Notepad++","https://notepad-plus-plus.org/downloads/"},
  {"Python.Python.3.15","https://www.python.org/downloads/windows/"},
  {"Microsoft.PowerToys","https://github.com/microsoft/PowerToys/releases/latest"},
  {"FilesCommunity.Files","https://files.community/download"},
  {"CXWorld.CapFrameX","https://www.capframex.com/download"},
  {"CrystalDewWorld.CrystalDiskInfo","https://crystalmark.info/en/software/crystaldiskinfo/"},
  {"LibreHardwareMonitor.LibreHardwareMonitor","https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/releases/latest"},
  {"REALiX.HWiNFO","https://www.hwinfo.com/download/"},
  {"CPUID.CPU-Z","https://www.cpuid.com/softwares/cpu-z.html"},
  {"TechPowerUp.GPU-Z","https://www.techpowerup.com/gpuz/"},
  {"Resplendence.LatencyMon","https://www.resplendence.com/latencymon"},
  {"Intel.PresentMon","https://github.com/GameTechDev/PresentMon/releases/latest"},
  {"mtkennerly.ludusavi","https://github.com/mtkennerly/ludusavi/releases/latest"},
  {"Klocman.BulkCrapUninstaller","https://www.bcuninstaller.com/"},
  {"7zip.7zip","https://www.7-zip.org/download.html"},
  {"Wagnardsoft.ISLC","https://www.wagnardsoft.com/"},
  {"OCBase.OCCT.Personal","https://www.ocbase.com/download"},
  {"CrystalDewWorld.CrystalDiskMark","https://crystalmark.info/en/software/crystaldiskmark/"},
  {"smartmontools.smartmontools","https://www.smartmontools.org/"}
 };
 public static string Site(Package p){
  if(p==null||Setup.Find(p.Key)!=p)return null;
  if(p.Web)return p.Key;
  return Sources.TryGetValue(p.Key,out var url)?url:null;
 }
 public static bool Direct(Package p)=>p!=null&&Setup.Find(p.Key)==p&&(p.Key=="Brave.Brave"||p.Key=="Valve.Steam"||p.Key=="Discord.Discord");
 internal static bool Eligible(int code)=>code==Setup.NoWing||code==unchecked((int)0x8A15000F)||code==unchecked((int)0x8A150014);
 internal static bool Allowed(Package p,Uri url){
  if(!Direct(p)||url==null||!url.IsAbsoluteUri||url.Scheme!="https"||!url.IsDefaultPort||url.UserInfo!=""||url.Fragment!="")return false;
  var host=url.IdnHost;
  switch(p.Key){
   case "Brave.Brave":return host=="github.com"&&url.AbsolutePath.StartsWith("/brave/brave-browser/releases/",StringComparison.Ordinal)&&url.AbsolutePath.EndsWith("/BraveBrowserStandaloneSilentSetup.exe",StringComparison.Ordinal)||host=="release-assets.githubusercontent.com";
   case "Valve.Steam":return (host=="cdn.fastly.steamstatic.com"||host=="cdn.akamai.steamstatic.com")&&url.AbsolutePath=="/client/installer/SteamSetup.exe";
   case "Discord.Discord":return host=="discord.com"&&url.AbsolutePath=="/api/download"||((host=="stable.dl2.discordapp.net"||host=="dl.discordapp.net"||host=="dl-alt.discordapp.net")&&url.AbsolutePath.EndsWith("/DiscordSetup.exe",StringComparison.Ordinal));
   default:return false;
  }
 }
 internal static bool RightSigner(Package p,string name){
  if(!Direct(p))return false;
  switch(p.Key){
   case "Brave.Brave":return name=="Brave Software, Inc.";
   case "Valve.Steam":return name=="Valve Corp."||name=="Valve Corporation";
   case "Discord.Discord":return name=="Discord Inc."||name=="Discord, Inc.";
   default:return false;
  }
 }
 static async Task Download(Package p,string file){
  Uri url=new Uri(p.Key=="Brave.Brave"?"https://github.com/brave/brave-browser/releases/latest/download/BraveBrowserStandaloneSilentSetup.exe":
   p.Key=="Valve.Steam"?"https://cdn.fastly.steamstatic.com/client/installer/SteamSetup.exe":"https://discord.com/api/download?platform=win&arch=x64");
  using(var cancel=new System.Threading.CancellationTokenSource(TimeSpan.FromMinutes(6)))
  using(var client=new System.Net.Http.HttpClient(new System.Net.Http.HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,CheckCertificateRevocationList=true})){
   client.DefaultRequestHeaders.UserAgent.ParseAdd("Vertice/"+Build.Version+"");
   var token=cancel.Token;
   for(int step=0;step<6;step++){
    if(!Allowed(p,url))throw new InvalidDataException();
    using(var response=await client.GetAsync(url,System.Net.Http.HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false)){
     if((int)response.StatusCode>=300&&(int)response.StatusCode<400&&response.Headers.Location!=null){url=new Uri(url,response.Headers.Location);continue;}
     const long max=450L*1024*1024;
     long? expected=response.Content.Headers.ContentLength;
     if(response.StatusCode!=HttpStatusCode.OK||expected>max)throw new IOException();
     using(var src=await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
     using(var abort=token.Register(()=>src.Dispose()))
     using(var dst=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
      var buf=new byte[65536];int n;
      while((n=await src.ReadAsync(buf,0,buf.Length,token).ConfigureAwait(false))>0){if(dst.Length+n>max)throw new InvalidDataException();dst.Write(buf,0,n);}
      dst.Flush(true);if(dst.Length<100000||(expected.HasValue&&dst.Length!=expected.Value))throw new IOException();
     }
     return;
    }
   }
   throw new InvalidDataException();
  }
 }
 internal static int Vendor(Package p,Action<string> notify,Func<bool> paused){
  if(!Direct(p))return Setup.InvalidPackage;
  string dir=Path.Combine(Setup.Root,"oficial-"+Guid.NewGuid().ToString("N")),file=Path.Combine(dir,"setup.exe");
  try{
   notify("Baixando do fabricante…");
   Saves.CheckLocation(Setup.Root);
   if(Directory.CreateDirectory(dir).Attributes.HasFlag(FileAttributes.ReparsePoint))return Setup.InvalidPackage;
   Download(p,file).GetAwaiter().GetResult();
   using(var guard=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
    notify("Verificando o editor e a assinatura digital…");
    if(!Setup.Authenticode(file,true))return Setup.InvalidPackage;
    using(var cert=new System.Security.Cryptography.X509Certificates.X509Certificate2(System.Security.Cryptography.X509Certificates.X509Certificate.CreateFromSignedFile(file))){
     if(!RightSigner(p,cert.GetNameInfo(System.Security.Cryptography.X509Certificates.X509NameType.SimpleName,false)))return Setup.InvalidPackage;
    }
    if(paused())return 1223;
    notify("Aguardando o instalador do fabricante…");
    var start=new ProcessStartInfo(file,p.Key=="Valve.Steam"?"/S":p.Key=="Discord.Discord"?"-s":""){UseShellExecute=true,WorkingDirectory=dir};
    using(var proc=Process.Start(start)){if(proc==null)return Setup.CannotStart;proc.WaitForExit();return proc.ExitCode;}
   }
  }catch(InvalidDataException){return Setup.InvalidPackage;}
  catch(System.ComponentModel.Win32Exception ex){return ex.NativeErrorCode;}
  catch{return unchecked((int)0x8A150107);}
  finally{try{File.Delete(file);Directory.Delete(dir);}catch{}}
 }
 public static string Repair(){
  if(Setup.VersionInfo()!="")return "WinGet já responde. Nenhuma alteração necessária.";
  try{
   string exe=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
   const string cmd=" -NoProfile -NonInteractive -Command \"try { Appx\\Add-AppxPackage -RegisterByFamilyName -MainPackage Microsoft.DesktopAppInstaller_8wekyb3d8bbwe -ErrorAction Stop } catch {exit 1}\"";
   var psi=new ProcessStartInfo(exe,cmd){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Environment.SystemDirectory};
   psi.EnvironmentVariables["PSModulePath"]=Path.Combine(Path.GetDirectoryName(exe),"Modules");
   using(var proc=Process.Start(psi)){if(proc==null||!proc.WaitForExit(45000))return "O registro ainda não respondeu. Aguarde e use Verificar.";}
   for(int i=0;i<5;i++){if(Setup.VersionInfo()!="")return "O WinGet voltou a responder.";System.Threading.Thread.Sleep(550);}
  }catch{}
  return "Registro indisponível. Atualize o Instalador de Aplicativo pela Microsoft Store e use Verificar.";
 }
 internal static bool Exact(string output,string id){
  if(string.IsNullOrWhiteSpace(output)||string.IsNullOrWhiteSpace(id))return false;
  return output.Split('\r','\n').Any(s=>s.Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries).Contains(id,StringComparer.OrdinalIgnoreCase));
 }
 internal static bool WingHas(Package p){
  if(!p.Wing||Setup.Find(p.Key)!=p)return false;
  try{
   using(var proc=Process.Start(Setup.WingInfo("list --id "+p.Key+" --exact --source winget --accept-source-agreements --disable-interactivity"))){
    if(proc==null)return false;
    var read=proc.StandardOutput.ReadToEndAsync();var errors=proc.StandardError.ReadToEndAsync();
    if(!proc.WaitForExit(20000)){try{proc.Kill();}catch{}return false;}
    return proc.ExitCode==0&&Task.WaitAll(new Task[]{read,errors},1500)&&Exact(read.Result,p.Key);
   }
  }catch{return false;}
 }
 public static bool Found(Package p,bool wing){
  try{
   if(p==null||Setup.Find(p.Key)!=p||p.Web)return false;
   if(p.Local)return Setup.LocalPresent(p,Setup.InstalledVersions());
   if(p.Key=="Brave.Brave")return BraveBridge.Trusted(BraveBridge.Locate());
   var list=Snapshot.ListRegistry(false);
   if(p.Match(list)!=null)return true;
   if(p.Key=="Klocman.BulkCrapUninstaller"&&list!=null&&list.Any(t=>t.StartsWith("Bulk Crap Uninstaller ",StringComparison.OrdinalIgnoreCase)))return true;
   return wing&&WingHas(p);
  }catch{return false;}
 }
 public static volatile bool NeedsRestart;
 public const int NotVerified=-9010;
 public const int Already=unchecked((int)0x8A150061);
 public static int Confirm(int result,Func<bool> found){
  var state=Setup.Outcome(result);
  if(state!=InstallState.Installed&&state!=InstallState.Present)return result;
  return found()?result:NotVerified;
 }
 public static int Execute(Job job,string folder,Action<string> notify,bool direct,Func<bool> paused){
  var p=job.Item;job.Manufacturer=false;
  notify("Conferindo o inventário local…");
  if(Found(p,false))return Already;
  if(paused())return 1223;
  var code=Setup.Execute(job,folder,notify);
  if(direct&&Direct(p)&&Eligible(code)&&!paused()){
   job.Manufacturer=true;
   code=Vendor(p,notify,paused);
  }
  bool restart=code==3010||code==unchecked((int)0x8A150109),newer=code==1638||code==5100;
  if(restart||newer){
   notify("Verificando a instalação no Windows…");
   if(Found(p,false)){if(restart)NeedsRestart=true;return restart?0:Already;}
   return code;
  }
  return Confirm(code,()=>{
   notify("Verificando a instalação no Windows…");
   for(int i=0;i<3;i++){if(Found(p,i==2&&!job.Manufacturer))return true;if(i<2)System.Threading.Thread.Sleep(850);}
   return false;
  });
 }
 internal static string Report(Plan plan){
  int success=plan.Jobs.Count(j=>j.Done),fail=plan.Jobs.Count(j=>j.State==InstallState.Failed&&j.Code!=NotVerified);
  return "Confirmados "+success+"   |   Falhas "+fail+"   |   Pendências "+(plan.Jobs.Count-success-fail)+"\r\n"+
   string.Join("\r\n",plan.Jobs.Select(j=>j.Item.Name+"   |   "+j.Item.Key+"   |   "+j.Status+"   |   "+(j.State==InstallState.Pending||j.State==InstallState.Running?"—":"0x"+j.Code.ToString("X8"))+(j.Manufacturer?"   |   Fonte direta":"")));
 }
 internal static bool CsvColumns(string line){
  if(line==null||line.Length>1024)return false;
  var names=line.TrimStart('\uFEFF').Split(',').Select(x=>x.Trim().Trim('"').ToLowerInvariant()).ToArray();
  return names.Length==names.Distinct().Count()&&new[]{"url","username","password"}.All(names.Contains);
 }
 internal static bool CsvHeader(string path){
  var f=new FileInfo(path);if(f.Length==0||f.Length>64*1024*1024||f.Attributes.HasFlag(FileAttributes.ReparsePoint))return false;
  using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,1)){
   byte[] data=new byte[1024];int n=0;while(n<data.Length){int b=input.ReadByte();if(b<0)return false;if(b==10)return input.Position<f.Length&&CsvColumns(Encoding.UTF8.GetString(data,0,n));data[n++]=(byte)b;}
   return false;
  }
 }
 // Só o endereço da pasta fica guardado, na conta do Windows.
 public static string PasswordFolder{
  get{try{return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Vertice","PastaSenhas","") as string??"";}catch{return "";}}
  set{try{Registry.SetValue(@"HKEY_CURRENT_USER\Software\Vertice","PastaSenhas",value);}catch{}}
 }
 public static string BraveCheck(){
  try{
   string folder=PasswordFolder;
   if(folder==""||!Directory.Exists(folder))return "Pasta não encontrada. Escolha de novo a pasta do CSV.";
   Saves.CheckLocation(folder);
   var files=Directory.EnumerateFiles(folder,"*.csv",SearchOption.TopDirectoryOnly).Take(51).ToArray();
   if(files.Length==0)return "Nenhum CSV nesta pasta.";
   if(files.Length>50)return "Mais de 50 arquivos. Escolha uma pasta só com os CSV das senhas.";
   int ok=files.Count(CsvHeader);
   return ok+" de "+files.Length+" CSV com cabeçalho compatível e conteúdo após o cabeçalho. "+(BraveBridge.Trusted(BraveBridge.Locate())?"Assinatura do Brave confirmada.":"Brave ausente ou assinatura não confirmada.")+" A conferência não valida as senhas. Confira o total importado no Brave.";
  }catch{return "Não foi possível verificar a pasta com segurança. Confira permissões e arquivos em uso.";}
 }
}


// Retomada da fila autorizada, por uma única vez, no perfil atual.
static class Resume23 {
 const string Reg=@"Software\Microsoft\Windows\CurrentVersion\RunOnce",Name="Vertice-Retomar-230";
 static string Ticket=>Path.Combine(Setup.Root,"retomada-230.dat");
 static string Exe=>Assembly.GetExecutingAssembly().Location;
 static string Command=>"\""+Exe+"\" --retomar-fila";
 [DllImport("kernel32.dll")]static extern ulong GetTickCount64();
 internal static long Boot=>DateTime.UtcNow.Subtract(TimeSpan.FromMilliseconds(GetTickCount64())).Ticks;
 internal static string Digest(byte[] bytes){using(var sha=System.Security.Cryptography.SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");}
 internal static bool Can(Plan p)=>p!=null&&p.Jobs.Count>0&&p.Jobs.Any(x=>x.State==InstallState.Restart)&&p.Jobs.All(x=>x.Done||x.State==InstallState.Pending||x.State==InstallState.Restart);
 internal static string Bind(string exeHash,Plan p,string folder,bool direct)=>Digest(Encoding.UTF8.GetBytes(exeHash+"\n"+p.Encode()+"\n"+folder+"\n"+(direct?"1":"0")));
 internal static bool TimeOk(long scheduled,long priorBoot,long now,long boot)=>now>scheduled&&now-scheduled<=TimeSpan.FromDays(3).Ticks&&boot>priorBoot+TimeSpan.FromSeconds(6).Ticks&&boot>=scheduled-TimeSpan.FromSeconds(3).Ticks;
 public static bool Arm(Plan p,string folder,bool direct){
  try{
   if(!Can(p)||Command.Length>259||folder.Any(char.IsControl)||folder.Length>1024||Exe.Contains("%"))return false;
   Saves.CheckLocation(Path.GetDirectoryName(Exe));Saves.CheckLocation(Setup.Root);
   if(File.GetAttributes(Exe).HasFlag(FileAttributes.ReparsePoint))return false;
   if(p.Jobs.Any(x=>x.Item.Local&&!x.Done))Saves.CheckLocation(folder);
   if(File.Exists(Ticket))return false;
   using(var k=Registry.CurrentUser.CreateSubKey(Reg)){
    if(k.GetValueNames().Contains(Name,StringComparer.OrdinalIgnoreCase))return false;
    var data=string.Join("\n",DateTime.UtcNow.Ticks.ToString(),Boot.ToString(),folder,direct?"1":"0",Bind(Digest(File.ReadAllBytes(Exe)),p,folder,direct));
    var safe=System.Security.Cryptography.ProtectedData.Protect(Encoding.UTF8.GetBytes(data),null,System.Security.Cryptography.DataProtectionScope.CurrentUser);
    using(var f=new FileStream(Ticket,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(safe,0,safe.Length);f.Flush(true);}
    try{k.SetValue(Name,Command,RegistryValueKind.String);return true;}catch{Disarm();throw;}
   }
  }catch{return false;}
 }
 public static bool Exists=>File.Exists(Ticket);
 public static void Disarm(){
  try{
   using(var k=Registry.CurrentUser.OpenSubKey(Reg,true))if(Equals(k?.GetValue(Name,null,RegistryValueOptions.DoNotExpandEnvironmentNames),Command))k.DeleteValue(Name,false);
   var f=new FileInfo(Ticket);
   if(f.Exists&&!f.Attributes.HasFlag(FileAttributes.ReparsePoint))File.Move(Ticket,Ticket+"."+Guid.NewGuid().ToString("N")+".used");
  }catch{}
 }
 public static bool Take(Plan p,out string folder,out bool direct){
  folder="";direct=false;
  try{
   Saves.CheckLocation(Setup.Root);
   var f=new FileInfo(Ticket);if(!Can(p)||!f.Exists||f.Length>8192||f.Attributes.HasFlag(FileAttributes.ReparsePoint))return false;
   var data=Encoding.UTF8.GetString(System.Security.Cryptography.ProtectedData.Unprotect(File.ReadAllBytes(Ticket),null,System.Security.Cryptography.DataProtectionScope.CurrentUser)).Split('\n');
   if(data.Length!=5||!TimeOk(long.Parse(data[0]),long.Parse(data[1]),DateTime.UtcNow.Ticks,Boot))return false;
   if(data[4]!=Bind(Digest(File.ReadAllBytes(Exe)),p,data[2],data[3]=="1"))return false;
   if(p.Jobs.Any(j=>j.Item.Local&&!j.Done))Saves.CheckLocation(data[2]);
   Disarm();if(Exists)return false;
   folder=data[2];direct=data[3]=="1";return true;
  }catch{return false;}
 }
}

static class BraveBridge {
 public static string Address(bool passwords)=>passwords?"brave://password-manager/settings":"brave://bookmarks/";
 public static bool ManagerPage(string url)=>url=="brave://password-manager/settings"||url=="chrome://password-manager/settings";
 public static bool ImportLabel(string text)=>new[]{"Selecionar arquivo","Select file","Escolher arquivo"}.Contains((text??"").Trim(),StringComparer.OrdinalIgnoreCase);
 public static string Locate(){
  foreach(var root in new[]{Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.LocalApplicationData}){
   string file=Path.Combine(Environment.GetFolderPath(root),@"BraveSoftware\Brave-Browser\Application\brave.exe");
   if(File.Exists(file))return file;
  }return null;
 }
 public static bool Trusted(string file){
  if(string.IsNullOrEmpty(file)||!File.Exists(file)||!Setup.Authenticode(file))return false;
  using(var cert=new System.Security.Cryptography.X509Certificates.X509Certificate2(System.Security.Cryptography.X509Certificates.X509Certificate.CreateFromSignedFile(file))){
   return cert.GetNameInfo(System.Security.Cryptography.X509Certificates.X509NameType.SimpleName,false)=="Brave Software, Inc.";
  }
 }
 public static void Open(bool passwords){
  string file=Locate();if(file==null)throw new FileNotFoundException();
  using(var guard=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
   if(!Trusted(file))throw new IOException();
   using(var app=Process.Start(new ProcessStartInfo(file,passwords?"--app="+Address(true):Address(false)){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(file)})){
    if(app==null)throw new IOException();
   }
  }
 }
}
sealed class GameScan{
 public string[] Titles;
 public long Bytes;
 public string Summary=>Titles.Length+(Titles.Length==1?" jogo":" jogos")+"   ·   "+(Bytes<1024?Bytes+" B":Bytes<1048576?Logic.F(Bytes/1024d," KB"):Logic.F(Bytes/1048576d," MB"));
 public static GameScan Parse(string raw){
  var json=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=32*1024*1024,RecursionLimit=64};
  var response=json.DeserializeObject(raw) as Dictionary<string,object>;
  if(response==null||response.ContainsKey("errors"))throw new InvalidDataException();
  var games=(Dictionary<string,object>)response["games"];var overall=(Dictionary<string,object>)response["overall"];
  var names=new List<string>();
  foreach(var entry in games){
   var data=(Dictionary<string,object>)entry.Value;
   if((string)data["decision"]!="Processed")throw new InvalidDataException();
   if(string.IsNullOrWhiteSpace(entry.Key)||entry.Key.Length>512||entry.Key.Any(char.IsControl))throw new InvalidDataException();
   names.Add(entry.Key);
  }
  var bytes=Convert.ToInt64(overall["processedBytes"]);
  if(bytes<0||bytes>long.MaxValue-16777216L||names.Count!=Convert.ToInt32(overall["processedGames"])||names.Count!=Convert.ToInt32(overall["totalGames"]))throw new InvalidDataException();
  return new GameScan{Titles=names.OrderBy(x=>x,StringComparer.Ordinal).ToArray(),Bytes=bytes};
 }
}
static class Saves {
 public const string Receipt="vertice.sha256";
 public const string Expected="5192FD1EF31B5718CDB787D3F41ABDCCA8682BA4CBAD31812D44CA6630EC2C0C";
 const string ArchiveHash="F47A8AD8C708F01D2EB124704973BEFFAB205E292F5287A10FC4A101F8D68706";
 const string Source="https://github.com/mtkennerly/ludusavi/releases/download/v0.31.0/ludusavi-v0.31.0-win64.zip";
 public static string Root=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Vertice","Ludusavi-031");
 public static string Exe=>Path.Combine(Root,"ludusavi.exe");
 public static string Config=>Path.Combine(Root,"perfil");
 public static string Quote(string arg){
  if(string.IsNullOrWhiteSpace(arg)||arg.Contains("\"")||arg.Any(char.IsControl)||arg.EndsWith("\\"))throw new InvalidDataException();
  return "\""+arg+"\"";
 }
 static string Hash(Stream stream){
  using(var sha=System.Security.Cryptography.SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
 }
 static string HashFile(string path){
  if(File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))throw new InvalidDataException();
  using(var stream=File.OpenRead(path))return Hash(stream);
 }
 public static bool Verified(string file){
  try{return new FileInfo(file).Length<100000000&&HashFile(file)==Expected;}catch{return false;}
 }
 public static void CheckLocation(string path){
  if(!Path.IsPathRooted(path)||new Uri(path).IsUnc||path.IndexOf(':',2)>=0)throw new InvalidDataException();
  var drive=new DriveInfo(Path.GetPathRoot(path));if(drive.DriveType!=DriveType.Fixed&&drive.DriveType!=DriveType.Removable)throw new InvalidDataException();
  for(var dir=new DirectoryInfo(path);dir!=null;dir=dir.Parent)if(dir.Exists&&dir.Attributes.HasFlag(FileAttributes.ReparsePoint))throw new InvalidDataException();
 }
 public static async Task Install(){
  CheckLocation(Root);Directory.CreateDirectory(Root);
  if(Verified(Exe))return;
  if(File.Exists(Exe))throw new InvalidDataException("Já existe outro executável na pasta. Confira a integridade antes de continuar.");
  using(var client=new System.Net.Http.HttpClient{Timeout=TimeSpan.FromMinutes(3),MaxResponseContentBufferSize=64000000}){
   client.DefaultRequestHeaders.UserAgent.ParseAdd("Vertice/"+Build.Version+"");
   using(var response=await client.GetAsync(Source).ConfigureAwait(false)){
    response.EnsureSuccessStatusCode();
    var bytes=await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
    Stage(bytes,Root);
   }
  }
 }
 public static void Stage(byte[] bytes,string root){
    CheckLocation(root);
    using(var input=new MemoryStream(bytes,false)){
     if(Hash(input)!=ArchiveHash)throw new InvalidDataException("O download não corresponde ao pacote verificado.");
     input.Position=0;
     using(var zip=new System.IO.Compression.ZipArchive(input,System.IO.Compression.ZipArchiveMode.Read)){
      var entry=zip.GetEntry("ludusavi.exe");
      if(entry==null||entry.Length>100000000)throw new InvalidDataException();
      string tmp=Path.Combine(root,Guid.NewGuid().ToString("N")+".tmp");
      try{
       using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))using(var binary=entry.Open())binary.CopyTo(output);
       if(!Verified(tmp))throw new InvalidDataException("O executável não passou na verificação.");
       File.Move(tmp,Path.Combine(root,"ludusavi.exe"));
      }finally{if(File.Exists(tmp))File.Delete(tmp);}
     }
    }
 }
 static void Walk(string root,string dir,int depth,List<string> lines){
  if(depth>80||File.GetAttributes(dir).HasFlag(FileAttributes.ReparsePoint))throw new InvalidDataException();
  foreach(var path in Directory.EnumerateFileSystemEntries(dir)){
   var attr=File.GetAttributes(path);if(attr.HasFlag(FileAttributes.ReparsePoint))throw new InvalidDataException();
   if(attr.HasFlag(FileAttributes.Directory)){Walk(root,path,depth+1,lines);continue;}
   var rel=path.Substring(root.Length+1);
   if(rel.Equals(Receipt,StringComparison.OrdinalIgnoreCase))continue;
   if(lines.Count>=100000||rel.Any(char.IsControl))throw new InvalidDataException();
   lines.Add(HashFile(path)+"  "+rel);
  }
 }
 static string Manifest(string root){
  root=Path.GetFullPath(root).TrimEnd('\\');CheckLocation(root);
  var lines=new List<string>();Walk(root,root,0,lines);
  if(lines.Count==0)throw new InvalidDataException("A pasta não contém arquivos de backup.");
  lines.Sort(StringComparer.Ordinal);
  return "VTX-SAVES-1\n"+string.Join("\n",lines);
 }
 public static void Seal(string root){
  string body=Manifest(root);
  using(var f=new FileStream(Path.Combine(root,Receipt),FileMode.CreateNew,FileAccess.Write,FileShare.None)){
   byte[] data=Encoding.UTF8.GetBytes(body);f.Write(data,0,data.Length);f.Flush(true);
  }
 }
 public static bool Validate(string root){
  try{
   CheckLocation(root);var f=new FileInfo(Path.Combine(root,Receipt));
   return f.Exists&&f.Length<64000000&&!f.Attributes.HasFlag(FileAttributes.ReparsePoint)&&File.ReadAllText(f.FullName)==Manifest(root);
  }catch{return false;}
 }

 static string Run(string exe,string cfg,string args,string[] games){
  CheckLocation(cfg);Directory.CreateDirectory(cfg);
  using(var guard=File.Open(exe,FileMode.Open,FileAccess.Read,FileShare.Read)){
   if(Hash(guard)!=Expected)throw new InvalidDataException("Ludusavi não encontrado ou com versão diferente da esperada.");
   var psi=new ProcessStartInfo(exe,"--config "+Quote(cfg)+" "+args){
    WorkingDirectory=Path.GetDirectoryName(exe),UseShellExecute=false,CreateNoWindow=true,
    RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8
   };
   using(var child=Process.Start(psi)){
    if(child==null)throw new IOException();
    var output=child.StandardOutput.ReadToEndAsync();var errors=child.StandardError.BaseStream.CopyToAsync(Stream.Null);
    if(games!=null){
     var payload=Encoding.UTF8.GetBytes(string.Join("\n",games)+"\n");
     child.StandardInput.BaseStream.Write(payload,0,payload.Length);
    }
    child.StandardInput.Close();
    if(!child.WaitForExit(1800000)){
     if(!child.HasExited)child.Kill();
     throw new TimeoutException();
    }
    errors.GetAwaiter().GetResult();
    string raw=output.GetAwaiter().GetResult();
    if(child.ExitCode!=0)throw new IOException("Falha do Ludusavi.");
    return raw;
   }
  }
 }
 public static GameScan Scan(string exe,string cfg,string folder,bool update){
  CheckLocation(folder);
  string cmd=(update?"--try-manifest-update ":"--no-manifest-update ")+"backup --preview --no-cloud-sync --api --path "+Quote(folder);
  return GameScan.Parse(Run(exe,cfg,cmd,null));
 }
 [DllImport("kernel32.dll",EntryPoint="CreateDirectoryW",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
 static extern bool ReserveFolder(string path,IntPtr security);
 public static GameScan Create(string exe,string cfg,string folder,GameScan preview){
  CheckLocation(folder);
  if(Directory.Exists(folder)||File.Exists(folder)||preview==null||preview.Titles.Length==0)throw new InvalidDataException("Escolha uma pasta nova e confira os jogos detectados.");
  if(new DriveInfo(Path.GetPathRoot(folder)).AvailableFreeSpace<preview.Bytes+16777216L)throw new IOException("Sem espaço.");
  if(!ReserveFolder(folder,IntPtr.Zero))throw new IOException("Não foi possível criar a pasta de backup.");
  CheckLocation(folder);
  var result=GameScan.Parse(Run(exe,cfg,"--no-manifest-update backup --force --no-cloud-sync --api --format simple --path "+Quote(folder),preview.Titles));
  if(result.Titles.Length==0||!preview.Titles.SequenceEqual(result.Titles)||result.Bytes!=preview.Bytes)throw new InvalidDataException("Cópia parcial. Confira a pasta e faça uma nova prévia.");
  var readback=PreviewRestore(exe,cfg,folder);
  if(!result.Titles.SequenceEqual(readback.Titles))throw new InvalidDataException("A prévia de recuperação não reconheceu todos os jogos.");
  Seal(folder);if(!Validate(folder))throw new InvalidDataException("A verificação da cópia não passou.");
  return result;
 }
 public static GameScan PreviewRestore(string exe,string cfg,string folder){
  CheckLocation(folder);
  return GameScan.Parse(Run(exe,cfg,"--no-manifest-update restore --preview --no-cloud-sync --api --path "+Quote(folder),null));
 }
 public static void OpenRestore(string folder){
  if(!Validate(folder))throw new InvalidDataException("A integridade do backup não foi confirmada.");
  if(!Verified(Exe))throw new IOException();
  var cfg=Path.Combine(Root,"leitura-"+Guid.NewGuid().ToString("N"));
  CheckLocation(cfg);Directory.CreateDirectory(cfg);
  string path=folder.Replace('\\','/').Replace("'","''");
  File.WriteAllText(Path.Combine(cfg,"config.yaml"),"restore:\n  path: '"+path+"'\ncloud:\n  synchronize: false\n",new UTF8Encoding(false));
  var manifest=Path.Combine(Config,"manifest.yaml");
  if(File.Exists(manifest))File.Copy(manifest,Path.Combine(cfg,"manifest.yaml"),false);
  using(var guard=File.Open(Exe,FileMode.Open,FileAccess.Read,FileShare.Read)){
   if(Hash(guard)!=Expected)throw new IOException();
   using(var p=Process.Start(new ProcessStartInfo(Exe,"--config "+Quote(cfg)+" --no-manifest-update gui"){UseShellExecute=false,WorkingDirectory=Root})){
    if(p==null)throw new IOException();
   }
  }
 }
}


sealed class AppChoice{
 public readonly string Title,Family,Product,Note;
 public bool Protected=>Product==null;
 public string StoreUri=>Protected?null:"ms-windows-store://pdp/?ProductId="+Product;
 public AppChoice(string title,string family,string product,string note){
  Title=title;Family=family.Contains("_")?family:family+"_8wekyb3d8bbwe";Product=product;Note=note;
 }
}
static class CleanCatalog{
 public static readonly int[] Tips={5,24,25,22,26,37,38,39,40,41,42};
 public static readonly AppChoice[] Apps={
  new AppChoice("Microsoft Clipchamp","Clipchamp.Clipchamp_yxz26nhyzhsrt","9P1J8S7CCWWT","Exporte os projetos e preserve os arquivos de mídia."),
  new AppChoice("Microsoft Solitaire Collection","Microsoft.MicrosoftSolitaireCollection","9WZDNCRFHWD2","Confira o progresso e a sincronização dos jogos."),
  new AppChoice("Central de Comentários","Microsoft.WindowsFeedbackHub","9NBLGGH4R32N","Confira os rascunhos e os comentários enviados."),
  new AppChoice("Microsoft Notícias","Microsoft.BingNews","9WZDNCRFHVFW","Confira as preferências de notícias."),
  new AppChoice("Clima","Microsoft.BingWeather","9WZDNCRFJ3Q2","Confira os locais salvos."),
  new AppChoice("Filmes e TV","Microsoft.ZuneVideo","9WZDNCRFJ3P2","Confira os downloads e o acesso à biblioteca."),
  new AppChoice("Media Player","Microsoft.ZuneMusic","9WZDNCRFJ3PT","Preserve suas listas de reprodução."),
  new AppChoice("Xbox","Microsoft.GamingApp",null,"Biblioteca e integração com jogos."),
  new AppChoice("Game Bar","Microsoft.XboxGamingOverlay",null,"Recursos de jogos e captura."),
  new AppChoice("Gaming Services","Microsoft.GamingServices",null,"Serviços de jogos da Microsoft."),
  new AppChoice("Microsoft Store","Microsoft.WindowsStore",null,"Instalação e recuperação de aplicativos."),
  new AppChoice("Instalador de Aplicativo","Microsoft.DesktopAppInstaller",null,"Mantém o acesso ao WinGet.")
 };
 public static bool Optional(string family)=>Apps.Any(a=>!a.Protected&&a.Family==family);
}
sealed class LocalCare{
 readonly string root;
 public LocalCare(string folder){root=folder;}
 public static LocalCare Live()=>new LocalCare(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Vertice","Manutencao-v1"));
 string Location(string name){
  Saves.CheckLocation(root);
  string file=Path.Combine(root,name+".txt");
  if(File.Exists(file)&&File.GetAttributes(file).HasFlag(FileAttributes.ReparsePoint))throw new IOException();
  return file;
 }
 void Create(string name,string text){
  string path=Location(name);Directory.CreateDirectory(root);Saves.CheckLocation(root);
  var tmp=Path.Combine(root,Guid.NewGuid().ToString("N")+".tmp");
  using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
   var bytes=Encoding.UTF8.GetBytes(text);f.Write(bytes,0,bytes.Length);f.Flush(true);
  }
  File.Move(tmp,path);
 }
 string Read(string key){
  string p=Location(key);if(!File.Exists(p))return null;
  using(var f=File.OpenRead(p)){
   if(f.Length<1||f.Length>512)throw new InvalidDataException();
   using(var r=new StreamReader(f,new UTF8Encoding(false,true),false))return r.ReadToEnd();
  }
 }
 public bool Listed(string family){
  try{return CleanCatalog.Optional(family)&&Read("app-"+family)=="VTX-STORE-1|"+family;}catch{return false;}
 }
 public bool Remember(string family){
  if(!CleanCatalog.Optional(family))return false;
  try{if(!Listed(family))Create("app-"+family,"VTX-STORE-1|"+family);return Listed(family);}catch{return false;}
 }
 static string Encode(string key,int mode){
  if(!ServiceCare.Allowed(key)||(mode!=2&&mode!=12))throw new InvalidDataException();
  return "VTX-SVC-1|"+Environment.MachineName+"|"+key+"|"+mode;
 }
 public int ReadService(string key){
  if(!ServiceCare.Allowed(key))return -2;
  try{
   string raw=Read("svc-"+key);
   if(raw==null)return -1;
   return raw==Encode(key,2)?2:raw==Encode(key,12)?12:-2;
  }catch{return -2;}
 }
 public void Save(string key,int mode){string text=Encode(key,mode);Create("svc-"+key,text);}
 public void Archive(string key,int mode){
  if((mode!=2&&mode!=12)||ReadService(key)!=mode)throw new InvalidDataException();
  File.Move(Location("svc-"+key),Location("restaurado-"+key+"-"+Guid.NewGuid().ToString("N")));
 }
}
sealed class ServiceChoice{
 public readonly string Id,Title,Note;
 public ServiceChoice(string id,string title,string note){Id=id;Title=title;Note=note;}
}
sealed class ServiceCare{
 public static readonly ServiceChoice[] List={
  new ServiceChoice("Spooler","Impressão","O modo manual pode impedir a impressão em papel ou PDF."),
  new ServiceChoice("MapsBroker","Mapas baixados","A atualização de mapas offline pode parar."),
  new ServiceChoice("WMPNetworkSvc","Compartilhamento de mídia","Outros dispositivos podem perder acesso à biblioteca."),
  new ServiceChoice("Fax","Fax","O recebimento automático de fax pode parar."),
  new ServiceChoice("WSearch","Pesquisa do Windows","A busca e a indexação de arquivos e e-mails podem ficar limitadas.")
 };
 public static bool Allowed(string id)=>List.Any(a=>a.Id==id);
 public static string Args(string id,int mode){
  if(!Allowed(id)||!(mode==2||mode==3||mode==12))throw new InvalidDataException();
  return "config "+id+" start= "+(mode==2?"auto":mode==12?"delayed-auto":"demand");
 }
 public static string Describe(int mode)=>mode==2?"Automático":mode==12?"Automático com atraso":mode==3?"Manual":mode==4?"Desativado":"Indisponível";
 public static int Mode(string id){
  if(!Allowed(id))return -2;
  try{using(var k=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\"+id)){
   if(k==null||!(k.GetValue("Start") is int mode)||mode<2||mode>4)return -2;
   if(mode!=2)return mode;
   var delayed=k.GetValue("DelayedAutoStart",0);
   if(!(delayed is int d)||(d!=0&&d!=1))return -2;
   return d==1?12:2;
  }}catch{return -2;}
 }
 static bool Run(string id,int mode){
  var cmd=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"sc.exe"),Args(id,mode)){
   UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden,WorkingDirectory=Environment.SystemDirectory};
  using(var p=Process.Start(cmd)){
   if(p==null)return false;
   if(!p.WaitForExit(60000))throw new TimeoutException();
   return p.ExitCode==0;
  }
 }
 readonly LocalCare store;
 readonly Func<string,int> read;
 readonly Func<string,int,bool> set;
 public ServiceCare(LocalCare storage,Func<string,int> get,Func<string,int,bool> change){store=storage;read=get;set=change;}
 public static ServiceCare Live()=>new ServiceCare(LocalCare.Live(),Mode,Run);
 public bool Clear(string id,int prior){
  try{
   if(!Allowed(id)||(prior!=2&&prior!=12)||store.ReadService(id)!=prior||read(id)!=prior)return false;
   store.Archive(id,prior);return true;
  }catch{return false;}
 }
 public bool Change(string id,int prior,bool undo){
  if(!Allowed(id)||(prior!=2&&prior!=12))return false;
  try{
   int before=undo?3:prior,after=undo?prior:3;
   if(read(id)!=before||store.ReadService(id)!=(undo?prior:-1))return false;
   if(!undo)store.Save(id,prior);
   if(store.ReadService(id)!=prior||read(id)!=before)return false;
   bool ok;
   try{ok=set(id,after);}catch(System.ComponentModel.Win32Exception e)when(e.NativeErrorCode==1223){ok=false;}
   if(!ok){if(!undo)Clear(id,prior);return false;}
   if(read(id)!=after)return false;
   return !undo||Clear(id,prior);
  }catch{return false;}
 }
}


#if TOOLS

#endif


#if FINAL
static class InstallGuide {
 static readonly string[][] Groups={
  new[]{"Discord.Discord","Valve.Steam","EpicGames.EpicGamesLauncher","Blitz.Blitz","FxSound.FxSound"},
  new[]{"Brave.Brave","OpenAI.ChatGPT","VideoLAN.VLC","RevoUninstaller.RevoUninstaller","RARLab.WinRAR","SumatraPDF.SumatraPDF","Notepad++.Notepad++"},
  new[]{"CXWorld.CapFrameX","CrystalDewWorld.CrystalDiskInfo","LibreHardwareMonitor.LibreHardwareMonitor","REALiX.HWiNFO","CPUID.CPU-Z","TechPowerUp.GPU-Z","Resplendence.LatencyMon","Intel.PresentMon"},
  new[]{"AntibodySoftware.WizTree","Python.Python.3.15","qBittorrent.qBittorrent","rocksdanister.LivelyWallpaper","Microsoft.PowerToys","FilesCommunity.Files","mtkennerly.ludusavi","Klocman.BulkCrapUninstaller","7zip.7zip","Wagnardsoft.ISLC","OCBase.OCCT.Personal","CrystalDewWorld.CrystalDiskMark","smartmontools.smartmontools"}
 };
 public static Package[] Group(int id)=>id<0||id>=Groups.Length?new Package[0]:Groups[id].Select(Setup.Find).Where(x=>x!=null&&x.Wing).ToArray();
 public static Package[] Pick(int id,IEnumerable<string> apps)=>apps==null?new Package[0]:Group(id).Where(x=>x.Match(apps)==null).ToArray();
 public static string[] Check(Package[] items,string version,Func<Package,bool> local){
  var notices=new List<string>();
  if(items.Any(p=>p==null||p.Web||Setup.Find(p.Key)!=p))return new[]{"Lista incompatível com o catálogo."};
  if(items.Any(p=>p.Wing)&&string.IsNullOrWhiteSpace(version))notices.Add("WinGet indisponível. Verifique o Instalador de Aplicativo no catálogo.");
  foreach(var p in items.Where(x=>x.Local))if(!local(p))notices.Add(p.Name+"   ·   Confira o arquivo, a assinatura e a pasta.");
  return notices.ToArray();
 }
 public static string[] Inspect(Package[] items,string folder){
  var inventory=items.Any(p=>p.Local)?Setup.InstalledVersions():null;
  return Check(items,items.Any(p=>p.Wing)?Setup.VersionInfo():"",p=>{
   if(Setup.LocalPresent(p,inventory))return true;
   if(string.IsNullOrWhiteSpace(folder))return false;
   Saves.CheckLocation(folder);
   return Setup.ValidFile(p,Path.Combine(folder,p.Key));
  });
 }
}
#endif

// As malhas trazem vértices em milésimos, cor por face e as luzes da cena.
// A câmera usa o mesmo ponto de fuga da prévia, deslocado para a direita.
sealed class CockpitScene : Grid {
 readonly Viewport3D view=new Viewport3D();
 readonly MatrixCamera camera=new MatrixCamera();
 readonly AxisAngleRotation3D yaw=new AxisAngleRotation3D(new Vector3D(0,1,0),0),pitch=new AxisAngleRotation3D(new Vector3D(1,0,0),0);
 readonly ModelVisual3D root=new ModelVisual3D();
 readonly DispatcherTimer clock=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(34)};
 public bool Moving {get;private set;}
 public bool Light {get;private set;}
 public void Economy(bool on){Light=on;Pause();if(on)root.Content=null;else{int id=Theme;Theme=-1;Select(id);}}
 // Minimizado, a cena 3D sai da memória e volta ao restaurar.
 public void Rest(bool on){if(Light)return;if(on){Pause();root.Content=null;}else{int id=Theme;Theme=-1;Select(id);}}
 public bool Full {get;private set;}
 public bool Idle=>!clock.IsEnabled;
 public int Theme {get;private set;}=-1;
 public double Head=225;
 public bool Available=>root.Content!=null;
 double x,y,tx,ty;
 readonly Border veil=new Border();readonly Border tint=new Border();
 public CockpitScene(){
  IsHitTestVisible=false;ClipToBounds=true;Background=Brand.B("060C18");
  Children.Add(view);Children.Add(veil);Children.Add(tint);
  view.Camera=camera;view.Children.Add(root);
  var t=new Transform3DGroup();t.Children.Add(new RotateTransform3D(yaw));t.Children.Add(new RotateTransform3D(pitch));root.Transform=t;
  Moving=SystemParameters.ClientAreaAnimation && (RenderCapability.Tier>>16)>0 && RenderOptions.ProcessRenderMode!=RenderMode.SoftwareOnly;
  clock.Tick+=(s,e)=>Step();SizeChanged+=(s,e)=>Frame();
  Unloaded+=(s,e)=>Pause();
  IsVisibleChanged+=(s,e)=>{if(!IsVisible)Pause();};
 }
 public void Pause(){clock.Stop();tx=x;ty=y;}
 public void Motion(bool on){Moving=on;Pause();x=y=tx=ty=0;Rotate();}
 public void Aim(double u,double v){
  if(!Moving||!Available||!IsVisible)return;
  tx=Math.Max(-1,Math.Min(1,u));ty=Math.Max(-1,Math.Min(1,v));
  if(!clock.IsEnabled&&(Math.Abs(tx-x)+Math.Abs(ty-y)>.003))clock.Start();
 }
 void Step(){
  x+=(tx-x)*.24;y+=(ty-y)*.24;
  if(Math.Abs(tx-x)+Math.Abs(ty-y)<.003){x=tx;y=ty;clock.Stop();}
  Rotate();
 }
 void Rotate(){yaw.Angle=(.25+x*(Full?.64:.26))*180/Math.PI;pitch.Angle=((Theme==4?.32:.205)+y*(Full?.16:.092))*180/Math.PI;}
 public void Expand(bool full){Full=full;Frame();Rotate();}
 public void Frame(){
  double w=ActualWidth,h=ActualHeight;if(w<1||h<1)return;
  double cx=Full?w*.5:w*.745,cy=Full?h*.47:Head*.47;
  double scale=Full?Math.Min(w*.193,h*.253):Math.Min(Head*.276,w*.095);
  const double d=1/.095;
  camera.ViewMatrix=new Matrix3D(1,0,0,0,0,1,0,0,0,0,1,0,0,0,-d,1);
  camera.ProjectionMatrix=new Matrix3D(2*scale*d/w,0,0,0,0,2*scale*d/h,0,0,1-2*cx/w,2*cy/h-1,-64.0/63,-1,0,0,-64.0/63,0);
  var mask=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(0,1)};
  void Stop(double v,string col){mask.GradientStops.Add(new GradientStop(Brand.B(col).Color,Math.Min(1,v)));}
  Stop(0,"33050A14");Stop(.78*Head/h,"00050A14");Stop(Head/h,"73050A14");Stop((Head+90)/h,"E9050A14");Stop(1,"FB060B14");
  var shadow=new LinearGradientBrush{StartPoint=new Point(0,.5),EndPoint=new Point(1,.5)};
  shadow.GradientStops.Add(new GradientStop(Brand.B("FE050B16").Color,0));
  shadow.GradientStops.Add(new GradientStop(Brand.B("E9050B16").Color,.32));
  shadow.GradientStops.Add(new GradientStop(Brand.B("00050B16").Color,.69));
  shadow.Freeze();veil.Background=Full?Brushes.Transparent:shadow;
  mask.Freeze();tint.Background=Full?Brushes.Transparent:mask;
 }
 public void Select(int id){
  if(Theme==id)return;
  Pause();Theme=id;root.Content=null;if(Light)return;
  try{root.Content=Load(id);}catch(Exception e){Trace.WriteLine(e.GetType().Name);Moving=false;}
  Rotate();
 }
 static Model3DGroup Load(int id){
  using(var input=new MemoryStream(Convert.FromBase64String(CockpitModels.Shape(id))))
  using(var stream=new System.IO.Compression.GZipStream(input,System.IO.Compression.CompressionMode.Decompress))
  using(var memory=new MemoryStream()){
   stream.CopyTo(memory);memory.Position=0;
   using(var r=new BinaryReader(memory)){
    Point3D Read()=>new Point3D(r.ReadInt16()*.001,r.ReadInt16()*.001,r.ReadInt16()*.001);
    int n=r.ReadInt32();if(n<1||n>16384||4+21*n>memory.Length)throw new InvalidDataException();
    var result=new Model3DGroup();
    var p=new Point3DCollection(n*3+3);var uv=new PointCollection(n*3+3);
    int stride=256;var pixels=new int[stride*stride];
    for(int i=0;i<n;i++){
     int u=i%128*2,v=i/128*2;
     for(int j=0;j<3;j++){p.Add(Read());uv.Add(new Point((u+(j==1?1.02:.98))/stride,(v+(j==2?1.02:.98))/stride));}
     int color=(255<<24)|(r.ReadByte()<<16)|(r.ReadByte()<<8)|r.ReadByte();
     for(int a=0;a<2;a++)for(int b=0;b<2;b++)pixels[(v+a)*stride+u+b]=color;
    }
    // A última face, sem área, fixa os limites UV e evita que o WPF recorte a paleta.
    for(int j=0;j<3;j++){p.Add(new Point3D(0,0,0));uv.Add(new Point(j==0?0:1,j==1?0:1));}
    var tex=BitmapSource.Create(stride,stride,96,96,PixelFormats.Bgra32,null,pixels,stride*4);tex.Freeze();
    var ink=new ImageBrush(tex);RenderOptions.SetBitmapScalingMode(ink,BitmapScalingMode.NearestNeighbor);
    result.Children.Add(new AmbientLight(Colors.White));var mat=new DiffuseMaterial(ink);
    var geo=new MeshGeometry3D{Positions=p,TextureCoordinates=uv};
    result.Children.Add(new GeometryModel3D(geo,mat){BackMaterial=mat});
    var glow=new Dictionary<int,MeshGeometry3D>();
    while(memory.Position<memory.Length){
     var center=Read();double size=Read().X*.5;int cr=r.ReadByte(),cg=r.ReadByte(),cb=r.ReadByte();
     int key=(cr/64)*16+(cg/64)*4+cb/64;
     if(!glow.TryGetValue(key,out var mesh)){
      glow[key]=mesh=new MeshGeometry3D();
      var brush=new RadialGradientBrush();
      brush.GradientStops.Add(new GradientStop(Color.FromArgb(224,(byte)cr,(byte)cg,(byte)cb),0));
      brush.GradientStops.Add(new GradientStop(Color.FromArgb(0,(byte)cr,(byte)cg,(byte)cb),1));
      brush.GradientStops.Add(new GradientStop(Color.FromArgb(64,(byte)cr,(byte)cg,(byte)cb),.37));
      var m=new EmissiveMaterial(brush);result.Children.Add(new GeometryModel3D(mesh,m){BackMaterial=m});
     }
     foreach(int j in new[]{0,1,3,0,3,2}){
      int a=j%2,b=j/2;
      mesh.Positions.Add(center+new Vector3D((a*2-1)*size,(1-b*2)*size,.01));mesh.TextureCoordinates.Add(new Point(a,b));
     }
    }
    result.Freeze();return result;
   }
  }
 }
}

partial class Shell:Window{

 const string Mint="63E2BA",Amber="FFC07F",Violet="B296FF";
 bool doing;
 void Notice(string t,string s){if(!testing)MessageBox.Show(this,s,"Vértice  •  "+t,MessageBoxButton.OK,MessageBoxImage.Information);}
 bool Ask(string t,string s)=>!testing&&MessageBox.Show(this,s,"Vértice  •  "+t,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
 static Button Light(string t,Action a)=>Btn(Txt(t,13,"89BEFF",true),a,"Transparent",9,13);
 static FrameworkElement ItemRow(string name,string sub,UIElement action,string icon="blocks"){
  var left=new DockPanel();left.Children.Add(Sym(icon,Blue,17));left.Children.Add(Stack(Txt(name,15,White,true),Gap(Txt(sub,13,Soft),3)));
  return Box(Row(left,action),Card,13,13);
 }
 #if PREVIEW
 #endif


 string startNote="";
 static ProcessStartInfo Tool(string exe,string args,bool elevate=false){
  return new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,exe),args){UseShellExecute=true,Verb=elevate?"runas":"open",WorkingDirectory=Environment.SystemDirectory};
 }
 void OpenLocal(string exe,string args=""){
  if(testing)return;try{Process.Start(Tool(exe,args));}catch{Notice("Windows","O Windows não conseguiu abrir o componente.");}
 }
 static Task<int> RunTool(ProcessStartInfo info)=>Task.Run(()=>{using(var p=Process.Start(info)){if(p==null)return -1;p.WaitForExit();return p.ExitCode;}});
 static void ArchiveDns(Guid id){string f=NetChange.FileFor(id);File.Move(f,f+"."+Guid.NewGuid().ToString("N")+".bak");}
 void OpenSettings(string uri){if(!testing)try{Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});}catch{Notice("Windows","Este painel não está disponível.");}}
 void CopyBraveAddress(){if(testing)return;try{Clipboard.SetText(BraveBridge.Address(true));braveTip="Endereço copiado. Cole na barra de endereço do Brave.";}catch{braveTip="Use brave://password-manager/settings na barra do Brave.";}Go(page);}
 void OpenSV(){
  if(testing)return;string folder=Recovery23.PasswordFolder;
  try{if(folder==""||!Directory.Exists(folder))throw new DirectoryNotFoundException();Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"\""+folder+"\""){UseShellExecute=false});}catch{Notice("Senhas","Pasta não encontrada. Escolha de novo a pasta do CSV.");}
 }
 void PickSv(){
  if(testing)return;
  using(var d=new System.Windows.Forms.FolderBrowserDialog{Description="Pasta com o CSV das senhas",SelectedPath=Recovery23.PasswordFolder,ShowNewFolderButton=false})if(d.ShowDialog()==System.Windows.Forms.DialogResult.OK){Recovery23.PasswordFolder=d.SelectedPath;braveTip="Pasta escolhida: "+d.SelectedPath;}
  Go(page);
 }


 string appQuery="",procFilter="",opsNote="",removeNote="",sampled="";
 int procOrder,procSerial;
 sealed class Proc{
  public string Name;public int Id;public long Mem;public double Cpu=-1;
  public static List<Proc> Read(){
   var result=new List<Proc>();
   foreach(var p in Process.GetProcesses())using(p){
    try{
     var row=new Proc{Id=p.Id,Name=p.ProcessName,Mem=p.WorkingSet64};
     if(row.Id==0)continue;
     try{row.Cpu=p.TotalProcessorTime.TotalMilliseconds;}catch{}
     result.Add(row);
    }catch{}
   }
   return result;
  }
  public static async Task<List<Proc>> Sample(){
   var timer=Stopwatch.StartNew();var first=Read().ToDictionary(x=>x.Id);
   await Task.Delay(900).ConfigureAwait(false);var second=Read();
   double elapsed=Math.Max(1,timer.Elapsed.TotalMilliseconds)*Environment.ProcessorCount;
   foreach(var row in second){
    Proc earlier;row.Cpu=first.TryGetValue(row.Id,out earlier)&&earlier.Name==row.Name&&earlier.Cpu>=0&&row.Cpu>=earlier.Cpu?Math.Min(100,100*(row.Cpu-earlier.Cpu)/elapsed):-1;
   }
   return second;
  }
 }
 List<Proc> processes;
 async void SampleProcesses(){
  int seq=++procSerial;
  try{var rows=await Task.Run(()=>Proc.Sample());if(seq!=procSerial||closed)return;processes=rows;sampled=DateTime.Now.ToString("HH:mm:ss");}
  catch{processes=new List<Proc>();sampled="consulta sem acesso";}
  if(!closed&&page=="Processos")Go(page);
 }
 async void RemoveApp(string name,Package x){
  if(testing||doing||runningSetup||!x.Wing||Setup.Find(x.Key)!=x)return;
  if(!Ask("Desinstalação",name+"\n"+x.Key+"\n\nO Vértice salvará um perfil de reinstalação e tentará criar um ponto de restauração. O desinstalador pode apagar dados. Salve seus arquivos antes de continuar. Prosseguir?"))return;
  doing=true;removeNote="Verificando o WinGet e a proteção do sistema…";Go(page);
  try{
   var ok=await Task.Run(()=>Setup.VersionInfo()!=""&&x.Match(Snapshot.ListRegistry(false))==name);
   if(!ok){removeNote="WinGet indisponível ou inventário alterado. Revise no Windows.";return;}
   var copy=new RestoreSession();await Task.Run(()=>copy.Begin());
   if(copy.Number==0){removeNote="Ponto de restauração não confirmado. Remoção cancelada. Confira a Proteção do Sistema.";return;}
   try{
    Directory.CreateDirectory(Setup.Root);
    string file=Path.Combine(Setup.Root,"reinstalar-"+Guid.NewGuid().ToString("N")+".vtxpc");
    var kit=new Transfer();kit.Apps.Add(x);
    using(var sw=new StreamWriter(new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)))sw.Write(kit.Encode());
    int code=await RunTool(new ProcessStartInfo(Setup.WingPath,"uninstall --id "+x.Key+" --exact --source winget --disable-interactivity"){UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory,CreateNoWindow=true});
    var now=await Task.Run(()=>Snapshot.ListRegistry(false));
    removeNote=(code==0&&now!=null&&!now.Contains(name)?"A entrada saiu do inventário. Confira se há dados que deseja preservar.":"Remoção não confirmada. Confira o Windows.")+"\nPerfil de reinstalação   "+file;
   }finally{await Task.Run(()=>copy.End());}
  }catch{removeNote="A operação não foi confirmada. Confira a cópia e o inventário antes de tentar de novo.";}
  finally{doing=false;if(!closed){Go(page);Reload();}}
 }
 bool braveWaiting;
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint processId);
 static bool OpenImportPicker(){
  // Restrito à janela Brave em primeiro plano. Não acessa textos dos campos de senha ou o CSV.
  var handle=GetForegroundWindow();
  if(handle==IntPtr.Zero)return false;
  if(GetWindowThreadProcessId(handle,out uint pid)==0)return false;
  using(var proc=Process.GetProcessById((int)pid)){
   if(!proc.ProcessName.Equals("brave",StringComparison.OrdinalIgnoreCase)||proc.MainModule==null||
       !String.Equals(proc.MainModule.FileName,BraveBridge.Locate(),StringComparison.OrdinalIgnoreCase))return false;
  }
  var root=System.Windows.Automation.AutomationElement.FromHandle(handle);
  if(root==null||root.Current.ClassName!="Chrome_WidgetWin_1")return false;
  var title=root.Current.Name??"";
  if(!Includes(title,"gerenciador de senhas")&&!Includes(title,"password manager")&&!Includes(title,"gestor de palavras-passe"))return false;
  var filter=new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.ControlTypeProperty,System.Windows.Automation.ControlType.Button);


  var documents=root.FindAll(System.Windows.Automation.TreeScope.Descendants,new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.ControlTypeProperty,System.Windows.Automation.ControlType.Document));
  if(documents.Count!=1)return false;
  var doc=documents[0];
  if(!doc.TryGetCurrentPattern(System.Windows.Automation.ValuePattern.Pattern,out object accessible))return false;
  var location=(System.Windows.Automation.ValuePattern)accessible;
  if(!BraveBridge.ManagerPage(location.Current.Value))return false;
  var match=doc.FindAll(System.Windows.Automation.TreeScope.Descendants,filter).Cast<System.Windows.Automation.AutomationElement>().Where(b=>BraveBridge.ImportLabel(b.Current.Name)).ToList();
  if(match.Count!=1)return false;
  var picker=match[0];var name=picker.Current.Name??"";
  if(picker.Current.IsOffscreen||!picker.Current.IsEnabled||(!Includes(name,"selecionar arquivo")&&!Includes(name,"select file")&&!Includes(name,"escolher arquivo")))return false;
  if(!picker.TryGetCurrentPattern(System.Windows.Automation.InvokePattern.Pattern,out object action))return false;
  if(handle!=GetForegroundWindow()||!BraveBridge.ManagerPage(location.Current.Value))return false;
  ((System.Windows.Automation.InvokePattern)action).Invoke();return true;
 }
 async void GuidedBrave(){
  if(braveWaiting||testing)return;int attempt=0;
  braveWaiting=true;braveTip="Abrindo o gerenciador no Brave…";
  try{
   await Task.Run(()=>BraveBridge.Open(true));
   bool opened=false;
   for(;attempt<9&&!closed&&page=="Backup"&&backupTab==1;attempt++){
    await Task.Delay(600);if(closed||page!="Backup"||backupTab!=1)break;
    try{opened=await Task.Run(()=>OpenImportPicker());}catch{opened=false;}
    if(opened)break;
   }
   braveTip=opened?@"Seletor solicitado. Confirme o perfil e escolha o CSV das suas senhas.":@"O seletor não pôde ser confirmado. Use Importar senhas no Brave. Se a aba estiver vazia, copie o endereço interno abaixo e cole na barra do navegador.";
  }catch{braveTip="Não foi possível confirmar a assinatura ou iniciar o Brave. Use o endereço interno no navegador.";}
  finally{braveWaiting=false;if(!closed&&page=="Backup"&&backupTab==1)Go(page);}
 }
 void CopySv(){
  if(testing)return;
  try{Clipboard.SetText(Recovery23.PasswordFolder);braveTip="Caminho copiado. Cole no seletor do Brave e escolha o CSV.";}
  catch{braveTip="Não consegui copiar. Abra a pasta do CSV no seletor do Brave.";}Go(page);
 }


#if FINAL
 bool checkingInstall;
 async Task<string> InspectPlan(Plan shown){
  string signature=shown.Encode(),folder=vcFolder;
  var items=shown.Jobs.Where(j=>!j.Done).Select(j=>j.Item).ToArray();
  checkingInstall=true;
  if(page==InstallPage)Again();
  try{
   var issues=await Task.Run(()=>InstallGuide.Inspect(items,folder));
   if(page!=InstallPage||filter!=3||folder!=vcFolder||(draft??savedQueue)?.Encode()!=signature||closed)return null;
   return string.Join("\n",issues);
  }catch{return "Não foi possível conferir a fila. Confira a pasta e as permissões.";}
  finally{checkingInstall=false;if(!closed&&page==InstallPage)Again();}
 }
 async void CheckOnly(Plan shown){
  if(testing||checkingInstall||runningSetup)return;
  string msg=await InspectPlan(shown);
  if(msg!=null&&!closed)MessageBox.Show(this,msg==""?"Verificação local concluída. O catálogo online e os downloads serão consultados durante a instalação.":msg,"Vértice · verificação");
 }
#endif


#if TOOLS
#endif

 const string White="F0F6FF",Soft="A9BCD7",Blue="43DDFF",Card="0F1827",Line="1C2A41";
 static SolidColorBrush B(string hex)=>Brand.B(hex);
 StackPanel body;ScrollViewer scroll;
 readonly bool testing;bool compact;string page="Início";
 static Thickness M(double l,double t=0,double r=0,double b=0)=>new Thickness(l,t,r,b);
 static TextBlock Txt(string s,double size=15,string color=White,bool bold=false)=>new TextBlock{Text=s,FontSize=size,Foreground=B(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
 static Border Box(UIElement child,string color=Card,double pad=16,double radius=12)=>new Border{Child=child,Background=B(color),BorderBrush=B(Line),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(radius),Padding=new Thickness(pad)};
 static DockPanel Row(UIElement left,UIElement right){
  var panel=new DockPanel();DockPanel.SetDock(right,Dock.Right);panel.Children.Add(right);panel.Children.Add(left);return panel;
 }
 static StackPanel Horizontal(params UIElement[] items){var s=new StackPanel{Orientation=Orientation.Horizontal};foreach(var e in items)s.Children.Add(e);return s;}
 [ThreadStatic] static Dictionary<int,ControlTemplate> buttonTemplates;
 static Border Separator()=>new Border{Background=B(Line),Height=1};
 void Add(UIElement c,double top=12){if(compact)top=Math.Round(top*.54);var e=c as FrameworkElement; if(e!=null)e.Margin=M(0,top);body.Children.Add(c);}
 void Info(string s)=>Add(Txt(s,14,Soft),10);
 static void Attach(Grid g,UIElement e,int col,int row){Grid.SetColumn(e,col);Grid.SetRow(e,row);g.Children.Add(e);}
/*
ISC License

Copyright (c) 2026 Lucide Icons and Contributors

Permission to use, copy, modify, and/or distribute this software for any
purpose with or without fee is hereby granted, provided that the above
copyright notice and this permission notice appear in all copies.

THE SOFTWARE IS PROVIDED "AS IS" AND THE AUTHOR DISCLAIMS ALL WARRANTIES
WITH REGARD TO THIS SOFTWARE INCLUDING ALL IMPLIED WARRANTIES OF
MERCHANTABILITY AND FITNESS. IN NO EVENT SHALL THE AUTHOR BE LIABLE FOR
ANY SPECIAL, DIRECT, INDIRECT, OR CONSEQUENTIAL DAMAGES OR ANY DAMAGES
WHATSOEVER RESULTING FROM LOSS OF USE, DATA OR PROFITS, WHETHER IN AN
ACTION OF CONTRACT, NEGLIGENCE OR OTHER TORTIOUS ACTION, ARISING OUT OF
OR IN CONNECTION WITH THE USE OR PERFORMANCE OF THIS SOFTWARE.

---

The following Lucide icons are derived from the Feather project:

airplay, alert-circle, alert-octagon, alert-triangle, aperture, arrow-down-circle, arrow-down-left, arrow-down-right, arrow-down, arrow-left-circle, arrow-left, arrow-right-circle, arrow-right, arrow-up-circle, arrow-up-left, arrow-up-right, arrow-up, at-sign, calendar, cast, check, chevron-down, chevron-left, chevron-right, chevron-up, chevrons-down, chevrons-left, chevrons-right, chevrons-up, circle, clipboard, clock, code, columns, command, compass, corner-down-left, corner-down-right, corner-left-down, corner-left-up, corner-right-down, corner-right-up, corner-up-left, corner-up-right, crosshair, database, divide-circle, divide-square, dollar-sign, download, external-link, feather, frown, hash, headphones, help-circle, info, italic, key, layout, life-buoy, link-2, link, loader, lock, log-in, log-out, maximize, meh, minimize, minimize-2, minus-circle, minus-square, minus, monitor, moon, more-horizontal, more-vertical, move, music, navigation-2, navigation, octagon, pause-circle, percent, plus-circle, plus-square, plus, power, radio, rss, search, server, share, shopping-bag, sidebar, smartphone, smile, square, table-2, tablet, target, terminal, trash-2, trash, triangle, tv, type, upload, x-circle, x-octagon, x-square, x, zoom-in, zoom-out

The MIT License (MIT) (for the icons listed above)

Copyright (c) 2013-present Cole Bemis

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.


*/
static string PathFor(string id){switch(id){
case "activity":return "M22 12h-2.48a2 2 0 0 0-1.93 1.46l-2.35 8.36a.25.25 0 0 1-.48 0L9.24 2.18a.25.25 0 0 0-.48 0l-2.35 8.36A2 2 0 0 1 4.49 12H2";
case "minus":return "M5 12h14";
case "square":return "M5 3 h14 q2 0 2 2 v14 q0 2 -2 2 h-14 q-2 0 -2 -2 v-14 q0 -2 2 -2Z";
case "arrow-down":return "M12 5v14 M0 0 m19 12-7 7-7-7";
case "arrow-up":return "m5 12 7-7 7 7 M12 19V5";
case "gauge":return "m12 14 4-4 M3.34 19a10 10 0 1 1 17.32 0";
case "play":return "M5 5a2 2 0 0 1 3.008-1.728l11.997 6.998a2 2 0 0 1 .003 3.458l-12 7A2 2 0 0 1 5 19z";
case "pause":return "M15 3 h3 q1 0 1 1 v16 q0 1 -1 1 h-3 q-1 0 -1 -1 v-16 q0 -1 1 -1Z M6 3 h3 q1 0 1 1 v16 q0 1 -1 1 h-3 q-1 0 -1 -1 v-16 q0 -1 1 -1Z";
case "mic":return "M12 19v3 M19 10v2a7 7 0 0 1-14 0v-2 M12 2 h0 q3 0 3 3 v7 q0 3 -3 3 h0 q-3 0 -3 -3 v-7 q0 -3 3 -3Z";
case "arrow-left":return "m12 19-7-7 7-7 M19 12H5";
case "badge-info":return "M3.85 8.62a4 4 0 0 1 4.78-4.77 4 4 0 0 1 6.74 0 4 4 0 0 1 4.78 4.78 4 4 0 0 1 0 6.74 4 4 0 0 1-4.77 4.78 4 4 0 0 1-6.75 0 4 4 0 0 1-4.78-4.77 4 4 0 0 1 0-6.76 M12 16 L12 12 M12 8 L12.01 8";
case "blocks":return "M10 22V7a1 1 0 0 0-1-1H4a2 2 0 0 0-2 2v12a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-5a1 1 0 0 0-1-1H2 M15 2 h6 q1 0 1 1 v6 q0 1 -1 1 h-6 q-1 0 -1 -1 v-6 q0 -1 1 -1Z";
case "chart-no-axes-column":return "M5 21v-6 M12 21V3 M19 21V9";
case "check":return "M20 6 9 17l-5-5";
case "chevron-right":return "m9 18 6-6-6-6";
case "circle-check":return "M2 12 a10 10 0 1 0 20 0 a10 10 0 1 0 -20 0 M0 0 m16 9-5.5 5.5L8 12";
case "circle":return "M2 12 a10 10 0 1 0 20 0 a10 10 0 1 0 -20 0";
case "clipboard":return "M9 2 h6 q1 0 1 1 v2 q0 1 -1 1 h-6 q-1 0 -1 -1 v-2 q0 -1 1 -1Z M16 4h2a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2h2";
case "clock-3":return "M2 12 a10 10 0 1 0 20 0 a10 10 0 1 0 -20 0 M12 6v6h4";
case "cpu":return "M12 20v2 M12 2v2 M17 20v2 M17 2v2 M2 12h2 M2 17h2 M2 7h2 M20 12h2 M20 17h2 M20 7h2 M7 20v2 M7 2v2 M6 4 h12 q2 0 2 2 v12 q0 2 -2 2 h-12 q-2 0 -2 -2 v-12 q0 -2 2 -2Z M9 8 h6 q1 0 1 1 v6 q0 1 -1 1 h-6 q-1 0 -1 -1 v-6 q0 -1 1 -1Z";
case "eye":return "M2.062 12.348a1 1 0 0 1 0-.696 10.75 10.75 0 0 1 19.876 0 1 1 0 0 1 0 .696 10.75 10.75 0 0 1-19.876 0 M9 12 a3 3 0 1 0 6 0 a3 3 0 1 0 -6 0";
case "fingerprint-pattern":return "M12 10a2 2 0 0 0-2 2c0 1.02-.1 2.51-.26 4 M14 13.12c0 2.38 0 6.38-1 8.88 M17.29 21.02c.12-.6.43-2.3.5-3.02 M2 12a10 10 0 0 1 18-6 M2 16h.01 M21.8 16c.2-2 .131-5.354 0-6 M5 19.5C5.5 18 6 15 6 12a6 6 0 0 1 .34-2 M8.65 22c.21-.66.45-1.32.57-2 M9 6.8a6 6 0 0 1 9 5.2v2";
case "gamepad-2":return "M6 11 L10 11 M8 9 L8 13 M15 12 L15.01 12 M18 10 L18.01 10 M17.32 5H6.68a4 4 0 0 0-3.978 3.59l-.017.152C2.604 9.416 2 14.456 2 16a3 3 0 0 0 3 3c1 0 1.5-.5 2-1l1.414-1.414A2 2 0 0 1 9.828 16h4.344a2 2 0 0 1 1.414.586L17 18c.5.5 1 1 2 1a3 3 0 0 0 3-3c0-1.545-.604-6.584-.685-7.258q-.01-.075-.017-.151A4 4 0 0 0 17.32 5";
case "group":return "M3 7V5c0-1.1.9-2 2-2h2 M17 3h2c1.1 0 2 .9 2 2v2 M21 17v2c0 1.1-.9 2-2 2h-2 M7 21H5c-1.1 0-2-.9-2-2v-2 M8 7 h5 q1 0 1 1 v3 q0 1 -1 1 h-5 q-1 0 -1 -1 v-3 q0 -1 1 -1Z M11 12 h5 q1 0 1 1 v3 q0 1 -1 1 h-5 q-1 0 -1 -1 v-3 q0 -1 1 -1Z";
case "hard-drive":return "M10 16h.01 M2.212 11.577a2 2 0 0 0-.212.896V18a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2v-5.527a2 2 0 0 0-.212-.896L18.55 5.11A2 2 0 0 0 16.76 4H7.24a2 2 0 0 0-1.79 1.11z M21.946 12.013H2.054 M6 16h.01";
case "history":return "M3 12a9 9 0 1 0 9-9 9.75 9.75 0 0 0-6.74 2.74L3 8 M3 3v5h5 M12 7v5l4 2";
case "house":return "M15 21v-8a1 1 0 0 0-1-1h-4a1 1 0 0 0-1 1v8 M3 10a2 2 0 0 1 .709-1.528l7-6a2 2 0 0 1 2.582 0l7 6A2 2 0 0 1 21 10v9a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z";
case "info":return "M2 12 a10 10 0 1 0 20 0 a10 10 0 1 0 -20 0 M12 16v-4 M12 8h.01";
case "layers":return "M12.83 2.18a2 2 0 0 0-1.66 0L2.6 6.08a1 1 0 0 0 0 1.83l8.58 3.91a2 2 0 0 0 1.66 0l8.58-3.9a1 1 0 0 0 0-1.83z M2 12a1 1 0 0 0 .58.91l8.6 3.91a2 2 0 0 0 1.65 0l8.58-3.9A1 1 0 0 0 22 12 M2 17a1 1 0 0 0 .58.91l8.6 3.91a2 2 0 0 0 1.65 0l8.58-3.9A1 1 0 0 0 22 17";
case "layout-grid":return "M4 3 h5 q1 0 1 1 v5 q0 1 -1 1 h-5 q-1 0 -1 -1 v-5 q0 -1 1 -1Z M15 3 h5 q1 0 1 1 v5 q0 1 -1 1 h-5 q-1 0 -1 -1 v-5 q0 -1 1 -1Z M15 14 h5 q1 0 1 1 v5 q0 1 -1 1 h-5 q-1 0 -1 -1 v-5 q0 -1 1 -1Z M4 14 h5 q1 0 1 1 v5 q0 1 -1 1 h-5 q-1 0 -1 -1 v-5 q0 -1 1 -1Z";
case "list-checks":return "M13 5h8 M13 12h8 M13 19h8 M0 0 m3 17 2 2 4-4 M0 0 m3 7 2 2 4-4";
case "memory-stick":return "M12 12v-2 M12 18v-2 M16 12v-2 M16 18v-2 M2 11h1.5 M20 18v-2 M20.5 11H22 M4 18v-2 M8 12v-2 M8 18v-2 M4 6 h16 q2 0 2 2 v6 q0 2 -2 2 h-16 q-2 0 -2 -2 v-6 q0 -2 2 -2Z";
case "menu":return "M4 5h16 M4 12h16 M4 19h16";
case "mic-off":return "M12 19v3 M15 9.34V5a3 3 0 0 0-5.68-1.33 M16.95 16.95A7 7 0 0 1 5 12v-2 M18.89 13.23A7 7 0 0 0 19 12v-2 M0 0 m2 2 20 20 M9 9v3a3 3 0 0 0 5.12 2.12";
case "mouse":return "M12 2 h0 q7 0 7 7 v6 q0 7 -7 7 h-0 q-7 0 -7 -7 v-6 q0 -7 7 -7Z M12 6v4";
case "network":return "M17 16 h4 q1 0 1 1 v4 q0 1 -1 1 h-4 q-1 0 -1 -1 v-4 q0 -1 1 -1Z M3 16 h4 q1 0 1 1 v4 q0 1 -1 1 h-4 q-1 0 -1 -1 v-4 q0 -1 1 -1Z M10 2 h4 q1 0 1 1 v4 q0 1 -1 1 h-4 q-1 0 -1 -1 v-4 q0 -1 1 -1Z M5 16v-3a1 1 0 0 1 1-1h12a1 1 0 0 1 1 1v3 M12 12V8";
case "package-open":return "M12 22v-9 M15.17 2.21a1.67 1.67 0 0 1 1.63 0L21 4.57a1.93 1.93 0 0 1 0 3.36L8.82 14.79a1.66 1.66 0 0 1-1.64 0L3 12.43a1.93 1.93 0 0 1 0-3.36z M20 13v3.87a2.06 2.06 0 0 1-1.11 1.83l-6 3.08a1.93 1.93 0 0 1-1.78 0l-6-3.08A2.06 2.06 0 0 1 4 16.87V13 M21 12.43a1.93 1.93 0 0 0 0-3.36L8.83 2.2a1.64 1.64 0 0 0-1.63 0L3 4.57a1.93 1.93 0 0 0 0 3.36l12.18 6.86a1.64 1.64 0 0 0 1.63 0z";
case "package":return "M11 21.73a2 2 0 0 0 2 0l7-4A2 2 0 0 0 21 16V8a2 2 0 0 0-1-1.73l-7-4a2 2 0 0 0-2 0l-7 4A2 2 0 0 0 3 8v8a2 2 0 0 0 1 1.73z M12 22V12 M3.29 7 12 12 20.71 7 M0 0 m7.5 4.27 9 5.15";
case "panels-top-left":return "M5 3 h14 q2 0 2 2 v14 q0 2 -2 2 h-14 q-2 0 -2 -2 v-14 q0 -2 2 -2Z M3 9h18 M9 21V9";
case "pill":return "m10.5 20.5 10-10a4.95 4.95 0 1 0-7-7l-10 10a4.95 4.95 0 1 0 7 7 M0 0 m8.5 8.5 7 7";
case "power":return "M12 2v10 M18.4 6.6a9 9 0 1 1-12.77.04";
case "search":return "m21 21-4.34-4.34 M3 11 a8 8 0 1 0 16 0 a8 8 0 1 0 -16 0";
case "server":return "M4 2 h16 q2 0 2 2 v4 q0 2 -2 2 h-16 q-2 0 -2 -2 v-4 q0 -2 2 -2Z M4 14 h16 q2 0 2 2 v4 q0 2 -2 2 h-16 q-2 0 -2 -2 v-4 q0 -2 2 -2Z M6 6 L6.01 6 M6 18 L6.01 18";
case "settings":return "M9.671 4.136a2.34 2.34 0 0 1 4.659 0 2.34 2.34 0 0 0 3.319 1.915 2.34 2.34 0 0 1 2.33 4.033 2.34 2.34 0 0 0 0 3.831 2.34 2.34 0 0 1-2.33 4.033 2.34 2.34 0 0 0-3.319 1.915 2.34 2.34 0 0 1-4.659 0 2.34 2.34 0 0 0-3.32-1.915 2.34 2.34 0 0 1-2.33-4.033 2.34 2.34 0 0 0 0-3.831A2.34 2.34 0 0 1 6.35 6.051a2.34 2.34 0 0 0 3.319-1.915 M9 12 a3 3 0 1 0 6 0 a3 3 0 1 0 -6 0";
case "shield-check":return "M20 13c0 5-3.5 7.5-7.66 8.95a1 1 0 0 1-.67-.01C7.5 20.5 4 18 4 13V6a1 1 0 0 1 1-1c2 0 4.5-1.2 6.24-2.72a1.17 1.17 0 0 1 1.52 0C14.51 3.81 17 5 19 5a1 1 0 0 1 1 1z M0 0 m9 12 2 2 4-4";
case "sliders-horizontal":return "M10 5H3 M12 19H3 M14 3v4 M16 17v4 M21 12h-9 M21 19h-5 M21 5h-7 M8 10v4 M8 12H3";
case "sparkles":return "M11.017 2.814a1 1 0 0 1 1.966 0l1.051 5.558a2 2 0 0 0 1.594 1.594l5.558 1.051a1 1 0 0 1 0 1.966l-5.558 1.051a2 2 0 0 0-1.594 1.594l-1.051 5.558a1 1 0 0 1-1.966 0l-1.051-5.558a2 2 0 0 0-1.594-1.594l-5.558-1.051a1 1 0 0 1 0-1.966l5.558-1.051a2 2 0 0 0 1.594-1.594z M20 2v4 M22 4h-4 M2 20 a2 2 0 1 0 4 0 a2 2 0 1 0 -4 0";
case "trash-2":return "M10 11v6 M14 11v6 M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6 M3 6h18 M8 6V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2";
case "undo-2":return "M9 14 4 9l5-5 M4 9h10.5a5.5 5.5 0 0 1 5.5 5.5 5.5 5.5 0 0 1-5.5 5.5H11";
case "undo":return "M3 7v6h6 M21 17a9 9 0 0 0-9-9 9 9 0 0 0-6 2.3L3 13";
case "usb":return "M9 7 a1 1 0 1 0 2 0 a1 1 0 1 0 -2 0 M3 20 a1 1 0 1 0 2 0 a1 1 0 1 0 -2 0 M4.7 19.3 19 5 M0 0 m21 3-3 1 2 2Z M9.26 7.68 5 12l2 5 M0 0 m10 14 5 2 3.5-3.5 M0 0 m18 12 1-1 1 1-1 1Z";
case "video":return "m16 13 5.223 3.482a.5.5 0 0 0 .777-.416V7.87a.5.5 0 0 0-.752-.432L16 10.5 M4 6 h10 q2 0 2 2 v8 q0 2 -2 2 h-10 q-2 0 -2 -2 v-8 q0 -2 2 -2Z";
case "wand-sparkles":return "m21.64 3.64-1.28-1.28a1.21 1.21 0 0 0-1.72 0L2.36 18.64a1.21 1.21 0 0 0 0 1.72l1.28 1.28a1.2 1.2 0 0 0 1.72 0L21.64 5.36a1.2 1.2 0 0 0 0-1.72 M0 0 m14 7 3 3 M5 6v4 M19 14v4 M10 2v2 M7 8H3 M21 16h-4 M11 3H9";
case "wrench":return "M14.7 6.3a1 1 0 0 0 0 1.4l1.6 1.6a1 1 0 0 0 1.4 0l3.106-3.105c.32-.322.863-.22.983.218a6 6 0 0 1-8.259 7.057l-7.91 7.91a1 1 0 0 1-2.999-3l7.91-7.91a6 6 0 0 1 7.057-8.259c.438.12.54.662.219.984z";
case "x":return "M18 6 6 18 M0 0 m6 6 12 12";
case "zap":return "M15.914 4a1.5 1.5 0 0 0-2.474-1.561l-9 9A1.5 1.5 0 0 0 5.5 14h4.002a.5.5 0 0 1 .471.666L8.086 20a1.5 1.5 0 0 0 2.475 1.56l9-9A1.5 1.5 0 0 0 18.5 10h-3.997a.5.5 0 0 1-.472-.667z";
default:return "M2 12 L22 12";}}

 [ThreadStatic] static Dictionary<string,DrawingImage> vectors;
 static Image Sym(string id,string color="ACC1DA",double size=18){
  if(vectors==null)vectors=new Dictionary<string,DrawingImage>();var key=id+"#"+color;
  if(!vectors.TryGetValue(key,out var icon)){
  var g=new DrawingGroup();using(var dc=g.Open()){
   dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,24,24));
   dc.DrawGeometry(null,new Pen(B(color),1.75){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round},Geometry.Parse(PathFor(id)));
  }icon=new DrawingImage(g);icon.Freeze();if(vectors.Count<384)vectors.Add(key,icon);}
  return new Image{Source=icon,Width=size,Height=size,Margin=M(0,0,10)};
 }
 static StackPanel Stack(params UIElement[] e){var s=new StackPanel();foreach(var v in e)s.Children.Add(v);return s;}
 static T Gap<T>(T e,double t=0,double r=0,double b=0,double l=0) where T:FrameworkElement{e.Margin=M(l,t,r,b);return e;}
 static Button Pill(string icon,string label,Action action,bool blue=false){
  var ink=blue?"041D32":White;var b=Btn(Horizontal(Sym(icon,ink,16),Txt(label,14,ink,true)),action,blue?"54DDFF":"1A2A43",9,14);b.VerticalAlignment=VerticalAlignment.Center;b.Padding=M(14,9,16,9);return b;
 }
 static Grid Columns(params FrameworkElement[] children){
  var panel=new Grid();int n=0;foreach(var child in children){if(n++>0)panel.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(13)});panel.ColumnDefinitions.Add(new ColumnDefinition());Attach(panel,child,panel.ColumnDefinitions.Count-1,0);}return panel;
 }
 bool narrow,collecting,reading,closed,resting;
 Snapshot snap=new Snapshot{subtitle="Lendo o sistema…"};
 readonly DispatcherTimer pulse=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
 readonly Meter meter=new Meter();
 readonly List<double[]> history=new List<double[]>();

 void StyleScroll(){
  if(SystemParameters.HighContrast)return;
  const string markup=@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type ScrollBar}'>
  <Style.Triggers>
   <Trigger Property='Orientation' Value='Vertical'>
    <Setter Property='Width' Value='12'/>
    <Setter Property='Template'>
     <Setter.Value>
      <ControlTemplate TargetType='{x:Type ScrollBar}'>
       <Grid Background='#0E121A'>
        <Track Name='PART_Track' IsDirectionReversed='True' Orientation='Vertical'>
         <Track.DecreaseRepeatButton>
          <RepeatButton Command='{x:Static ScrollBar.PageUpCommand}' Focusable='False' Opacity='0'/>
         </Track.DecreaseRepeatButton>
         <Track.Thumb>
          <Thumb>
           <Thumb.Template>
            <ControlTemplate TargetType='{x:Type Thumb}'>
             <Border Background='Transparent' Padding='3,1'>
              <Border Name='Grip' Background='#43536C' CornerRadius='4'/>
             </Border>
             <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Grip' Property='Background' Value='#77A8EE'/></Trigger>
             </ControlTemplate.Triggers>
            </ControlTemplate>
           </Thumb.Template>
          </Thumb>
         </Track.Thumb>
         <Track.IncreaseRepeatButton>
          <RepeatButton Command='{x:Static ScrollBar.PageDownCommand}' Focusable='False' Opacity='0'/>
         </Track.IncreaseRepeatButton>
        </Track>
       </Grid>
      </ControlTemplate>
     </Setter.Value>
    </Setter>
   </Trigger>
  </Style.Triggers>
 </Style>";
  Resources[typeof(ScrollBar)]=(Style)System.Windows.Markup.XamlReader.Parse(markup);
 }

 public Shell(bool test=false){
  // Sem isto, uma leitura iniciada antes de app.Run voltaria fora da linha da janela e derrubaria o programa.
  if(!(System.Threading.SynchronizationContext.Current is DispatcherSynchronizationContext))System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher));
  StyleScroll();testing=test;base.Title="Vértice "+Build.Version+"";
  var area=SystemParameters.WorkArea;Width=Math.Min(1360,area.Width);Height=Math.Min(840,area.Height);MinWidth=Math.Min(760,area.Width);MinHeight=Math.Min(530,area.Height);
  WindowStartupLocation=WindowStartupLocation.CenterScreen;FontFamily=new FontFamily("Segoe UI");Background=B("070C16");Foreground=B(White);UseLayoutRounding=true;IconWindow();
  WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=0,CornerRadius=new CornerRadius(0),ResizeBorderThickness=new Thickness(6),GlassFrameThickness=new Thickness(0),UseAeroCaptionButtons=false});
  var grid=new Grid{Background=B("070C16")};CreateTop(grid);meter.Capture=true;
  pulse.Tick+=async(s,e)=>await Beat();
  Loaded+=(s,e)=>{if(testing)return;pulse.Start();CheckNews();_=Beat();Reload();RyLoad();_=Updater.Clean(SelfPath);if(Updater.Enabled)LookForUpdate(false);int freed=FreeStuck();if(freed>0)optNote=freed+" cópia(s) presas de uma versão anterior foram liberadas.";if(ResumeRequested)ResumeAtLogin23();};
  StateChanged+=(s,e)=>{if(testing||scene.Light)return;bool low=WindowState==WindowState.Minimized;if(low==resting)return;resting=low;scene.Rest(low);if(low)GC.Collect();};
  Closing+=(s,e)=>{
   if(rySaving||doing||recovering23){e.Cancel=true;Notice("Em andamento","Aguarde o Windows terminar a operação.");return;}
   if(backupBusy){e.Cancel=true;backupTab=2;Go("Backup");Notice("Backup","Aguarde o fim da cópia antes de fechar.");return;}
   if(runningSetup){e.Cancel=true;stopQueue=true;filter=3;Go(InstallPage);Notice("Instalação","Pausa solicitada. Aguarde o instalador atual antes de fechar.");return;}
   stress?.Cancel();speed?.Cancel();
  };
  Closed+=(s,e)=>{closed=true;scene.Pause();pulse.Stop();watchClock.Stop();cpuDirect?.Dispose();_=Task.Run(()=>{meter.Dispose();sense?.Dispose();});};
  Resize(grid,Width,Height);Go(page);
 }
 readonly CockpitScene scene=new CockpitScene();
 readonly Grid surface=new Grid();
 readonly Border shade=new Border{Background=B("EF060B14"),IsHitTestVisible=false};
 TextBlock heading;
 Grid hero;
 async void Reload(){
  if(reading)return;reading=true;
  try{var next=await Task.Run(()=>Snapshot.Get());if(closed)return;snap=next;
   if(page=="Início"||page=="Hardware"||page=="Instalados"||page==InstallPage)Again();
  }catch{if(!closed)Info("Falha ao consultar o Windows.");}finally{reading=false;}
 }
 async Task Sample(){
  if(collecting||closed)return;collecting=true;
  try{var v=await Task.Run(()=>meter.Read());if(closed)return;Push(v);}catch{if(!closed)Push(Enumerable.Repeat(-1d,7).ToArray());}finally{collecting=false;}
 }
  static readonly string[] colors={"3FDEFF","AC8BFF","44E5C1","E994DA"};
 static string Count(string[] x)=>x==null?"—":x.Length.ToString();
 static Border Bar(double pct,string color){
  var inner=new Grid{Height=5};
  double part=Math.Min(100,Math.Max(0,pct));
  inner.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(part,GridUnitType.Star)});
  inner.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(100-part,GridUnitType.Star)});
  inner.Children.Add(new Border{Background=B(color),CornerRadius=new CornerRadius(3)});
  return new Border{Background=B("24334B"),CornerRadius=new CornerRadius(3),Child=inner,Margin=M(0,6)};
 }
 int filter,profile=1;


 readonly StackPanel fixedActions=new StackPanel();
 string alertText="";
 static int Priority(int i)=>Engine.Items[i].Input?0:Engine.Items[i].Domain==0?1:Engine.Items[i].Domain==2?2:3;
 static IEnumerable<int> RangeFor(string section)=>Engine.Section(section).OrderBy(Priority);
 static Button Enable(Button b,bool enabled){b.IsEnabled=enabled;b.Opacity=enabled?1:.62;return b;}
 void Again(){
  var y=scroll.VerticalOffset;Go(page);scroll.ScrollToVerticalOffset(y);
 }
 static TextBox Field(){
  return new TextBox{Background=B("121C2A"),BorderBrush=B("364764"),Foreground=B(White),CaretBrush=B(White),FontSize=15,Padding=new Thickness(9),MaxLength=100};
 }
 static bool Includes(string s,string query)=>Logic.Pt.CompareInfo.IndexOf(s,query,CompareOptions.IgnoreNonSpace|CompareOptions.IgnoreCase)>=0;
 readonly HashSet<Package> chosen=new HashSet<Package>();
 Plan savedQueue,draft;
 bool queueLoaded,queueError,runningSetup,probing;
 volatile bool stopQueue;
 string vcFolder=Setup.DefaultFolder(),wingVersion=null,setupTip="",currentStep="",queueFileBefore="";
 string jobInProgress="";
 const string InstallPage="Pós-formatação";
 public bool ResumeRequested=false;
 bool direct23,auto23,recovering23;
 async void Repair23(){
  if(testing||recovering23||runningSetup||checkingInstall||probing)return;
  if(!Ask("Recuperar WinGet","Solicitar ao Windows o registro do Instalador de Aplicativo da Microsoft para esta conta? Não altera fontes nem remove pacotes."))return;
  recovering23=true;setupTip="Verificando o registro do WinGet…";Again();
  try{setupTip=await Task.Run(()=>Recovery23.Repair());wingVersion=await Task.Run(()=>Setup.VersionInfo());}
  catch{setupTip="Registro indisponível. Abra a Microsoft Store para conferir o Instalador de Aplicativo.";}
  finally{recovering23=false;if(!closed&&page==InstallPage)Again();}
 }
 void RecoveryButtons(){
  Add(Strip(Enable(Pill("wrench",recovering23?"Conferindo…":"Recuperar WinGet",Repair23,true),!recovering23&&!checkingInstall&&!runningSetup&&!probing),
   Pill("package","Microsoft Store",()=>OpenOfficial(Recovery23.Store))));
 }
 async void CheckBrave23(){
  if(testing||braveWaiting)return;
  braveTip="Conferindo o cabeçalho do CSV e a assinatura…";braveWaiting=true;Again();
  try{braveTip=await Task.Run(()=>Recovery23.BraveCheck());}
  finally{braveWaiting=false;if(!closed&&page=="Backup"&&backupTab==1)Again();}
 }
 void CancelResume23(){
  if(testing||runningSetup||checkingInstall||!Ask("Retomada","Cancelar a retomada automática? A fila continuará salva."))return;
  try{using(var gate=LockQueue()){Resume23.Disarm();setupTip=Resume23.Exists?"Não foi possível cancelar. Verifique a pasta de registros.":"Retomada cancelada. A fila foi mantida.";}}catch{setupTip="A fila está em uso.";}
  Again();
 }
 async void ResumeAtLogin23(){
  if(testing)return;
  string folder;bool allow;
  try{
   using(var gate=LockQueue()){
    ReadPlan();
    if(!Resume23.Take(savedQueue,out folder,out allow)){setupTip="Retomada não validada. Revise a fila manualmente.";OpenTab(3);return;}
   }
   vcFolder=folder;direct23=allow;auto23=false;filter=3;Go(InstallPage);
   checkingInstall=true;
   var expected=savedQueue.Encode();var waiting=savedQueue.Jobs.Where(x=>x.State==InstallState.Restart).Select(x=>x.Item).ToArray();
   var seen=await Task.Run(()=>waiting.Where(x=>Recovery23.Found(x,true)).ToArray());bool found=seen.Length==waiting.Length;
   if(closed)return;
   using(var gate=LockQueue()){
    var q=Plan.Load(Setup.Journal);if(q==null||q.Encode()!=expected)throw new IOException();
    foreach(var done in q.Jobs.Where(x=>waiting.Contains(x.Item))){done.Code=seen.Contains(done.Item)?Recovery23.Already:Recovery23.NotVerified;done.State=Setup.Outcome(done.Code);}
    Plan.Save(Setup.Journal,q.Encode());
    Plan.Save(Path.Combine(Setup.Root,"retomada-"+Guid.NewGuid().ToString("N")+".txt"),Recovery23.Report(q));
    ReadPlan();
   }
   checkingInstall=false;
   setupTip=found?"Reinício confirmado. Inventário atualizado.":"Instalação anterior sem confirmação após reiniciar. A fila foi pausada.";
   if(page!=InstallPage||filter!=3||draft!=null||!string.Equals(folder,vcFolder,StringComparison.OrdinalIgnoreCase))return;
   Go(InstallPage);
   if(found&&!savedQueue.Complete)await BeginQueueCore(true);
  }catch{setupTip="Não foi possível retomar. Confira a fila e os registros.";if(!closed)OpenTab(3);}
  finally{if(!runningSetup)checkingInstall=false;}
 }

 async void Recheck23(){
  if(testing||checkingInstall||runningSetup||savedQueue==null||draft!=null||queueError)return;
  var expected=savedQueue.Encode();var copy=Plan.Decode(expected);
  checkingInstall=true;setupTip="Conferindo aplicativos no Windows…";Again();
  try{
   await Task.Run(()=>{
    foreach(var j in copy.Jobs){
     if(closed)return;
     if(Recovery23.Found(j.Item,false)){if(!j.Done){j.State=InstallState.Present;j.Code=Recovery23.Already;}}
     else if(j.Done){j.State=InstallState.Failed;j.Code=Recovery23.NotVerified;}
    }
   });
   if(closed)return;
   using(var gate=LockQueue()){
    if(Plan.Load(Setup.Journal)?.Encode()!=expected)throw new IOException();
    var id=Guid.NewGuid().ToString("N");
    File.Copy(Setup.Journal,Path.Combine(Setup.Root,"antes-conferencia-"+id+".vtxq"),false);
    Plan.Save(Path.Combine(Setup.Root,"conferencia-"+id+".txt"),Recovery23.Report(copy));
    Plan.Save(Setup.Journal,copy.Encode());
    if(copy.Encode()!=expected)Resume23.Disarm();
   }
   ReadPlan();setupTip="Conferência local concluída. Pacotes portáteis podem não ter registro no Windows.";
  }catch{setupTip="Falha ao conferir. Verifique os registros e outras janelas do Vértice.";}
  finally{checkingInstall=false;if(!closed&&page==InstallPage)Again();}
 }

 void ReadPlan(){
  if(testing||runningSetup)return;
  try{
   savedQueue=Plan.Load(Setup.Journal);queueError=false;queueFileBefore=savedQueue?.Encode()??"";
  }catch{queueError=true;savedQueue=null;setupTip="Não foi possível ler a fila salva. O arquivo foi preservado.";}
  queueLoaded=true;
 }
 void OpenTab(int tabId){filter=tabId;if(tabId==3&&draft==null&&!runningSetup)ReadPlan();Go(InstallPage);}
 async void ProbeWing(){
  if(probing||testing)return;probing=true;
  try{wingVersion=await Task.Run(()=>Setup.VersionInfo());}catch{wingVersion="";}
  probing=false;if(!closed&&page==InstallPage&&(filter==0||filter==3)&&!runningSetup)Again();
 }
 void OpenOfficial(string link){
  if(testing||string.IsNullOrEmpty(link)||!link.StartsWith("https://",StringComparison.Ordinal))return;
  try{Process.Start(new ProcessStartInfo(link){UseShellExecute=true});}catch{MessageBox.Show(this,"Não foi possível abrir o navegador.\n"+link,"Vértice");}
 }
 // Drivers e programas de fabricante só aparecem para quem tem a peça.
 static bool Suits(Package p)=>p.Key.Contains("ryzen-master")?Convert.ToString(Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0","VendorIdentifier",""))=="AuthenticAMD":p.Key.Contains("nvidia.com")?SystemData.Maker("NVIDIA"):p.Key.Contains("www.amd.com")?SystemData.Maker("AMD"):!p.Key.Contains("www.intel.com")||SystemData.Maker("INTEL");
 void BrowseVC(){
  if(testing||runningSetup)return;
  var pick=new OpenFileDialog{Title="Escolha um vcredist da pasta Visual C++",Filter="Instalador do Visual C++|vcredist*.exe",CheckFileExists=true};
  if(pick.ShowDialog(this)!=true)return;
  try{
   var path=pick.FileName;var match=Setup.Find(Path.GetFileName(path));
   if(new Uri(path).IsUnc||new DriveInfo(Path.GetPathRoot(path)).DriveType==DriveType.Network||match==null||!match.Local)throw new IOException();
   vcFolder=Path.GetDirectoryName(path);draft=null;setupTip="Pasta selecionada. Cada arquivo será validado antes de abrir.";
  }catch{setupTip="Selecione um dos instaladores do conjunto de junho de 2026 em uma unidade local.";}
  Go(page);
 }
 void ChangeSelection(Package p){
  if(runningSetup||p.Web)return;
  if(!chosen.Remove(p))chosen.Add(p);draft=null;Again();
 }
 void ShowCatalog(){
  if(!queueLoaded)ReadPlan();
  if(filter<0||filter>3)filter=0;
  if(filter==1)filter=0;
  Add(Switches(new[]{"Programas","Visual C++","Fila"+(runningSetup?"   ·   instalando":savedQueue!=null&&!savedQueue.Complete?"   ·   pendente":"")},filter==0?0:filter-1,k=>OpenTab(k==0?0:k+1)),0);
  if(setupTip.Length>0)Say(setupTip);
  if(filter==3){ShowJobs();return;}
  bool local=filter==2;
  if(local){
   Add(Row(Txt("Pacote de junho de 2026",17,White,true),Enable(Pill("package-open","Localizar pasta",BrowseVC),!runningSetup)));
   Info(vcFolder);
   Info("O Vértice verifica a assinatura da Microsoft e o SHA-256. Os pacotes antigos são opcionais para jogos que os exigem.");
  }else{
   if(wingVersion==null&&!probing)ProbeWing();
   string status=wingVersion==null?"Verificando o WinGet…":wingVersion==""?"WinGet indisponível":"WinGet "+wingVersion;
   var actions=Horizontal(Pill("history","Verificar",()=>{ProbeWing();Reload();}),Gap(Enable(Pill("list-checks","Marcar ausentes",()=>{
    if(snap.apps==null)return;foreach(var a in Setup.All.Where(x=>x.Wing&&x.Match(snap.apps)==null))chosen.Add(a);draft=null;Again();
   }),!runningSetup&&snap.apps!=null),0,0,0,7));
   Add(Row(Txt(status,15,wingVersion==""?"F7BD83":Blue,true),actions));
   if(wingVersion=="")RecoveryButtons();
#if FINAL
   QuickPicks();
   Info(Setup.All.Count(p=>p.Wing)+" pacotes do WinGet e "+Setup.All.Count(p=>p.Web)+" sites oficiais. Os atalhos somam os programas ausentes à seleção. A fila confere cada instalação no Windows.");
#else
   Info("16 pacotes do WinGet e 5 instalações assistidas. A detecção pelo Registro é aproximada. O WinGet confere novamente antes de instalar.");
#endif
  }
  int pos=0;
  foreach(var p in Setup.All.Where(a=>a.Local==local)){
   if(p.Web&&!Suits(p)){pos++;continue;}
   if(pos++==0)Add(Txt(local?"Visual C++ v14  ·  x64 e x86":"Aplicativos",18,White,true),16);
   if(local&&pos==3)Add(Txt("Legados  ·  somente por compatibilidade",16,"E3B880",true),18);
   if(!local&&pos==Build.Wing+1)Add(Txt("Instalação assistida  ·  sites oficiais",16,White,true),18);
   bool selected=chosen.Contains(p);
   string desc,icon;
   Button action;
   if(p.Web){
    desc=new Uri(p.Key).Host+"   ·   Confirme o modelo antes de baixar";icon="arrow-left";
    action=Pill("package-open","Site oficial",()=>OpenOfficial(p.Key));
   }else{
    string seen=p.Wing?p.Match(snap.apps):null;
    bool missing=local&&!File.Exists(Path.Combine(vcFolder,p.Key));
    bool present=local&&Setup.LocalPresent(p,snap.versions);
    string version=null;if(seen!=null&&snap.versions!=null)snap.versions.TryGetValue(seen,out version);
    desc=local?(present?"Versão igual ou mais recente detectada":missing?"Arquivo ausente nesta pasta":p.Key+"   ·   Arquivo encontrado"):p.Key+(seen!=null?"   ·   "+(version??"Detectado no Registro"):"");
    icon=selected?"circle-check":seen!=null||present?"check":"package";
    action=Enable((present||missing)&&!selected?Pill(present?"check":"info",present?"Já instalado":"Ausente",()=>{}):Check(selected,p.Name,()=>ChangeSelection(p)),!runningSetup&&(selected||!missing&&!present));
   }
   var left=new DockPanel();left.Children.Add(Sym(icon=="arrow-left"?"package-open":icon,selected?Blue:Soft));
   left.Children.Add(Stack(Txt(p.Name,15,White,true),Gap(Txt(desc,12,Soft),3,8)));
   Add(Box(Row(left,p.Wing&&wingVersion==""?(UIElement)Horizontal(Light("Site oficial",()=>OpenOfficial(Recovery23.Site(p))),action):action),selected?"14263F":Card,10),7);
  }
  if(runningSetup){Fixed(Row(Txt("Instalação em andamento",14,Blue),Pill("list-checks","Ver fila",()=>OpenTab(3),true)));return;}
  var clear=Enable(Pill("x","Limpar",()=>{chosen.Clear();draft=null;Again();}),chosen.Count>0);
  var review=Enable(Pill("eye","Revisar fila",()=>{
   ReadPlan();
   if(queueError||savedQueue!=null&&!savedQueue.Complete){setupTip="Conclua ou arquive a fila anterior para começar outra.";OpenTab(3);return;}
   draft=Plan.Create(chosen);setupTip="";OpenTab(3);
  },true),chosen.Count>0);
  Fixed(Row(Stack(Txt(chosen.Count+" na seleção",15,White,true),Txt(chosen.Count(a=>a.Local)+" locais  ·  "+chosen.Count(a=>a.Wing)+" via WinGet",12,Soft)),Horizontal(Enable(Pill("layers","Perfil",()=>{backupTab=0;Go("Backup");}),chosen.Count>0),Gap(clear,0,0,0,8),Gap(review,0,0,0,8))));
 }
 void ShowJobs(){
  var plan=draft??savedQueue;
  if(queueError){
   Info("Não é possível executar uma fila inválida. Abra a pasta para conferir a cópia local.");
   Add(Horizontal(Pill("package-open","Pasta de registros",OpenRecords),Pill("history","Arquivar fila inválida",ArchiveBroken)));return;
  }
  if(plan==null){
   Add(Box(Stack(Txt("Nenhum instalador na fila",17,White,true),Gap(Txt("Escolha os programas no catálogo e os pacotes locais em Visual C++.",14,Soft),6))));
   Add(Pill("package","Abrir catálogo",()=>OpenTab(0),true));return;
  }
  bool isReview=draft!=null;
  int total=plan.Jobs.Count,done=plan.Done,failed=plan.Jobs.Count(j=>!j.Done&&j.State!=InstallState.Pending&&j.State!=InstallState.Running);
  string caption=isReview?"Revisar instalação":runningSetup?"Instalando":plan.Complete?"Fila concluída":"Fila pausada";
  Add(Row(Txt(caption,19,White,true),Txt(Setup.FreeSpace(),13,Soft)));
  Add(Txt(done+" de "+total+" confirmados    ·    "+failed+" para revisar    ·    "+(total-done-failed)+" restantes",14,Soft),8);
  if(!runningSetup){
   if(wingVersion==null&&!probing&&plan.Jobs.Any(j=>j.Item.Wing&&!j.Done))ProbeWing();
   if(!isReview)Add(Enable(Pill("history","Conferir instalados",Recheck23),!checkingInstall));
   if(!testing&&Resume23.Exists)Add(Pill("x","Cancelar retomada automática",CancelResume23));
   if(!plan.Complete){
    if(plan.Jobs.Any(j=>!j.Done&&j.Item.Wing)&&(wingVersion==""||plan.Jobs.Any(j=>j.Code==Setup.NoWing)))RecoveryButtons();
    if(plan.Jobs.Any(j=>!j.Done&&Recovery23.Direct(j.Item)))Add(Enable(Pill(direct23?"circle-check":"circle","Usar instaladores oficiais se o WinGet faltar",()=>{direct23=!direct23;Again();},direct23),!checkingInstall));
    Add(Enable(Pill(auto23?"circle-check":"circle","Retomar após reinício solicitado pelo instalador",()=>{auto23=!auto23;Again();},auto23),!checkingInstall));
    if(direct23)Info("Brave, Discord e Steam podem ser baixados diretamente. O Vértice verifica a assinatura do fabricante. Para os demais, use Site oficial e depois Conferir instalados.");
    if(!Ry.IsAdmin&&plan.Jobs.Any(j=>!j.Done&&j.Item.Local))Add(ItemRow("Instalar sem perguntas repetidas","O Visual C++ pede permissão em cada pacote. Como administrador, a fila segue direto.",Pill("shield-check","Reabrir como administrador",AdminRestart),"shield-check"));
    if(auto23)Info("No próximo login após reiniciar, a fila autorizada pode continuar uma vez, sem reiniciar o PC por conta própria. Prazo de 72 horas.");
   }
  }
  var line=new Grid{Height=6};line.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(done,GridUnitType.Star)});line.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(total-done,GridUnitType.Star)});
  line.Children.Add(new Border{Background=B("4FA8FF"),CornerRadius=new CornerRadius(3)});Add(new Border{Child=line,Background=B("24344D"),CornerRadius=new CornerRadius(3)},8);
  if(runningSetup)Add(liveStep=Txt(currentStep,14,Blue,true));
  else if(!plan.Complete){
   Info("Sem atualização forçada. A instalação pode solicitar permissão do Windows. Pausar aguarda o item atual. Uma nova tentativa pode reiniciar o download.");
   if(plan.Jobs.Any(j=>j.State==InstallState.Interrupted))Add(Txt("Uma instalação foi interrompida. Confira se o instalador terminou antes de repetir.",14,"FFCB83"));
   if(plan.Jobs.Any(j=>j.Item.Legacy&&!j.Done))Add(Txt("Há pacotes legados na seleção. Confirme se o jogo exige essas versões.",14,"FFCB83"));
  }
#if FINAL
  if(!runningSetup&&!plan.Complete)Add(Enable(Pill("shield-check",checkingInstall?"Conferindo arquivos…":"Verificar sem instalar",()=>CheckOnly(plan)),!checkingInstall));
#endif
  if(plan.Jobs.Any(j=>j.Item.Local&&!j.Done))Info("Visual C++   ·   "+vcFolder);
  if(plan.Jobs.Any(j=>j.State==InstallState.Restart||j.State==InstallState.Blocked))Add(Txt("Reinicie o Windows antes de continuar. O Vértice não reinicia o PC sozinho.",14,"FFD08B"));
  foreach(var j in plan.Jobs){
   var p=j.Item;
   var left=Stack(Txt(p.Name,15,White,true),Gap(Txt(p.Key,12,Soft),3,8));
   var right=Txt(j.Status,13,j.Done?"79DDC1":j.State==InstallState.Pending?Soft:j.State==InstallState.Running?Blue:"FFBB84",true);
   right.MaxWidth=narrow?210:360;
   Add(Box(Row(left,!runningSetup&&!j.Done&&p.Wing?(UIElement)Horizontal(right,Gap(Light("Site oficial",()=>OpenOfficial(Recovery23.Site(p))),0,0,0,7)):right),j.State==InstallState.Running?"173457":Card,12),8);
  }
  if(!isReview&&!runningSetup)Add(Box(Txt(Recovery23.Report(plan).Split((char)13)[0],14,White,true)));
  if(!isReview&&!runningSetup){
   Add(Pill("history","Registros da instalação",OpenRecords));
   SettingsLink("package","Aplicativos instalados do Windows","ms-settings:appsfeatures");
   Info("Para remover um aplicativo, use o painel do Windows. Descartar a fila só arquiva o registro local.");
  }
  if(runningSetup)Fixed(Row(Txt(stopQueue?"Pausa solicitada":"Não feche o Vértice durante a instalação.",14,Soft),Enable(Pill("clock-3","Pausar após este",()=>{stopQueue=true;Again();}),!stopQueue)));
  else if(plan.Complete)Fixed(Row(Txt("Processamento finalizado",14,White,true),Pill("package","Voltar ao catálogo",()=>OpenTab(0),true)));
  else{
   var back=isReview?Pill("arrow-left","Editar seleção",()=>{draft=null;OpenTab(0);}):Pill("history","Arquivar fila",ArchiveQueue);
   Fixed(Row(Enable(back,!checkingInstall),Enable(Pill("check",isReview?"Confirmar instalação":"Revisar e retomar",BeginQueue,true),!checkingInstall&&!recovering23)));
  }
 }

 void OpenRecords(){
  if(testing)return;
  try{if(!Directory.Exists(Setup.Root))throw new IOException();Process.Start(new ProcessStartInfo{FileName=Setup.Root,UseShellExecute=true});}
  catch{MessageBox.Show(this,"Não foi possível abrir os registros locais.","Vértice");}
 }
 FileStream LockQueue(){
  var root=Directory.CreateDirectory(Setup.Root);
  if(root.Attributes.HasFlag(FileAttributes.ReparsePoint)||root.Parent.Attributes.HasFlag(FileAttributes.ReparsePoint))throw new IOException();
  return new FileStream(Path.Combine(root.FullName,"fila.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
 }
 void ArchiveBroken(){
  if(testing||runningSetup||!queueError)return;
  if(MessageBox.Show(this,"Mover a fila incompatível para o histórico e liberar uma nova seleção? O arquivo original será preservado.","Vértice",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  try{
   using(var gate=LockQueue()){
    var f=new FileInfo(Setup.Journal);
    if(f.Exists){
     if(f.Attributes.HasFlag(FileAttributes.ReparsePoint))throw new IOException();
     try{Plan.Load(Setup.Journal);}catch(InvalidDataException){
      File.Move(Setup.Journal,Path.Combine(Setup.Root,"incompativel-"+Guid.NewGuid().ToString("N")+".vtxq"));
       Resume23.Disarm();
     }
    }
   }
   setupTip="";OpenTab(3);
  }catch{Notice("Fila preservada","Confira permissões e feche outras instâncias antes de tentar de novo.");}
 }
 void ArchiveQueue(){
  if(testing||runningSetup||savedQueue==null)return;
  if(MessageBox.Show(this,"Arquivar o registro e liberar a fila? Nenhum aplicativo será removido.","Vértice",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  try{
   using(var gate=LockQueue()){
    if(Plan.Load(Setup.Journal)?.Encode()!=queueFileBefore)throw new IOException();
    File.Move(Setup.Journal,Path.Combine(Setup.Root,"arquivada-"+Guid.NewGuid().ToString("N")+".vtxq"));
    Resume23.Disarm();
   }
   setupTip="Fila arquivada. Sua seleção continua no catálogo.";ReadPlan();OpenTab(0);
  }catch{setupTip="Fila em uso ou alterada. Confira os registros.";OpenTab(3);}
 }
 TextBlock liveStep;
 async void BeginQueue(){await BeginQueueCore(false);}
 async Task BeginQueueCore(bool automatic){
  if(serviceBusy){MessageBox.Show(this,"Aguarde o término da alteração de serviço.");return;}
  if(recovering23||testing||runningSetup||queueError)return;
  if(doing||rySaving){Notice("Instalação","Aguarde a operação do Windows.");return;}
  var shown=draft??savedQueue;if(shown==null||shown.Complete)return;
  bool permitDirect=direct23,permitResume=auto23&&!automatic;
#if FINAL
  if(checkingInstall)return;
  if(backupBusy||speed!=null&&!speed.Done){Notice("Instalação","Aguarde a operação atual terminar.");return;}
  var issues=await InspectPlan(shown);
  if(issues==null||closed||runningSetup||queueError||serviceBusy||backupBusy||doing)return;
  if(automatic&&issues!=""){setupTip="Retomada pausada. "+issues;Again();return;}
  if(issues!=""&&MessageBox.Show(this,issues+"\n\nItens indisponíveis podem falhar e permanecer pendentes. Continuar para a confirmação?","Vértice · verificação",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
#endif
  var todo=shown.Jobs.Where(j=>!j.Done).ToArray();if(todo.Length==0)return;
  string consent="Instalar "+todo.Length+" item(ns) da lista revisada? Ao confirmar, você aceita os termos dos programas selecionados"+(todo.Any(j=>j.Item.Wing)?" e da fonte winget. A instalação usará a internet.":".")+"\n\nA fila salva o estado de cada item. Instalações podem exigir administrador ou reinício. Desinstalar depende do programa. O registro local não é uma imagem de recuperação do Windows.";
  if(permitDirect)consent+="\n\nNa falta do WinGet, autorizar os instaladores assinados de Brave, Discord ou Steam que estiverem na fila.";
  if(permitResume)consent+="\n\nSe um instalador solicitar reinício, autorizar o Vértice a retomar esta fila uma vez no próximo login. Não mova o executável.";
  if(todo.Any(j=>j.Code==Recovery23.NotVerified||j.State==InstallState.Interrupted||j.State==InstallState.Restart))consent+="\n\nHá itens sem confirmação. Confira se os instaladores anteriores terminaram antes de tentar de novo.";
  if(!automatic&&MessageBox.Show(this,consent,"Vértice · confirmar instalação",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  var work=Plan.Decode(shown.Encode());string folder=vcFolder;bool began=false;
  var restore=new RestoreSession();
  try{
   using(var gate=LockQueue()){
    var previous=Plan.Load(Setup.Journal);
    if((previous?.Encode()??"")!=queueFileBefore)throw new IOException();
    if(previous!=null&&draft!=null&&!previous.Complete)throw new IOException();
    if(previous!=null)File.Copy(Setup.Journal,Path.Combine(Setup.Root,"antes-"+Guid.NewGuid().ToString("N")+".vtxq"),false);
    if(Resume23.Exists)Resume23.Disarm();
    if(previous!=null&&draft!=null)Plan.Save(Path.Combine(Setup.Root,"concluida-"+Guid.NewGuid().ToString("N")+".vtxq"),previous.Encode());
    string stamp=DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,8);
    var reportPath=Path.Combine(Setup.Root,"relatorio-"+stamp+".txt");
    var recorded=work.Jobs.Select(j=>j.Item.Name+"   |   "+(j.Item.Match(snap.apps)??(j.Item.Local&&Setup.LocalPresent(j.Item,snap.versions)?"Versão compatível já presente":"Sem confirmação no inventário"))).ToArray();
    string header="Vértice "+Build.Version+"    "+DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss")+"\r\nAntes da tentativa\r\n"+string.Join("\r\n",recorded)+"\r\n\r\nResultados\r\n";
    Plan.Save(reportPath,header+Recovery23.Report(work));
    Plan.Save(Setup.Journal,work.Encode());began=true;
    runningSetup=true;stopQueue=false;currentStep="Preparando a fila…";setupTip="";draft=null;savedQueue=Plan.Decode(work.Encode());chosen.Clear();Go(InstallPage);
    if(todo.All(j=>j.Item.Wing)&&await Task.Run(()=>Setup.VersionInfo()=="")&&!(permitDirect&&todo.Any(j=>Recovery23.Direct(j.Item)))){
     await Task.Run(()=>{foreach(var j in work.Jobs.Where(x=>!x.Done)){j.Code=Recovery23.Found(j.Item,false)?Recovery23.Already:Setup.NoWing;j.State=Setup.Outcome(j.Code);}});Plan.Save(Setup.Journal,work.Encode());Plan.Save(reportPath,header+Recovery23.Report(work));wingVersion="";setupTip="WinGet indisponível. A fila ficou salva. Verifique o Instalador de Aplicativo e tente novamente.";return;
    }
    currentStep="Solicitando ponto de restauração ao Windows…";if(liveStep!=null)liveStep.Text=currentStep;
    if(Ry.IsAdmin)await Task.Run(()=>restore.Begin());Recovery23.NeedsRestart=false;
    if(stopQueue){setupTip="Pausa solicitada antes de iniciar.";return;}
    header+=(restore.Number==0?"Sem ponto de restauração confirmado.":"Ponto informado pelo Windows (novo ou existente) · "+restore.Number)+"\r\n";
    await Task.Run(()=>{
     Action checkpoint=()=>{
      var encoded=work.Encode();
      Plan.Save(Setup.Journal,encoded);
      Plan.Save(reportPath,header+Recovery23.Report(work));
      var copy=Plan.Decode(encoded);
      for(int i=0;i<copy.Jobs.Count;i++)copy.Jobs[i].State=work.Jobs[i].State;
      var activeJob=copy.Jobs.FirstOrDefault(j=>j.State==InstallState.Running);
      Dispatcher.Invoke(()=>{
       savedQueue=copy;jobInProgress=activeJob?.Item.Key??"";
       currentStep=activeJob==null?"Salvando resultado…":activeJob.Item.Name+"   ·   Preparando…";
       if(page==InstallPage&&filter==3)Again();
      });
     };
     work.Run(j=>Recovery23.Execute(j,folder,step=>{
      string key=j.Item.Key;string title=j.Item.Name+"   ·   "+step;
      Dispatcher.BeginInvoke(new Action(()=>{if(!runningSetup||jobInProgress!=key)return;currentStep=title;if(page==InstallPage&&filter==3&&liveStep!=null)liveStep.Text=title;}));
     },permitDirect,()=>stopQueue),()=>stopQueue,checkpoint);
    });
    setupTip=work.Complete?"Fila concluída."+(Recovery23.NeedsRestart?" Reinicie o PC quando puder para finalizar.":" Tudo conferido no Windows."):stopQueue?"Pausa concluída. Retome quando quiser.":"Há itens pendentes. Consulte os resultados antes de repetir.";
    if(permitResume&&Resume23.Can(work))setupTip+=Resume23.Arm(work,folder,permitDirect)?" Retomada agendada para o próximo login após reiniciar.":" Retomada indisponível. Reabra o Vértice após reiniciar.";
    auto23=false;direct23=false;
   }
  }catch{
   setupTip=began?"Fila interrompida. Confira o estado do instalador e os registros antes de repetir.":"Não foi possível reservar ou salvar a fila. Confira as permissões e outras janelas do Vértice.";
  }finally{
   if(restore.Number>0&&!await Task.Run(()=>restore.End()))setupTip+=" Não foi possível confirmar o encerramento do ponto de restauração.";
   runningSetup=false;jobInProgress="";liveStep=null;ReadPlan();
   if(page==InstallPage)Go(page);
   if(began)Reload();
   if(began&&!closed&&work.Jobs.Any(j=>j.Item.Key=="Brave.Brave"&&(j.State==InstallState.Installed||j.State==InstallState.Present))&&todo.Any(j=>j.Item.Key=="Brave.Brave")&&MessageBox.Show(this,"Brave disponível. Abrir o gerenciador para escolher o perfil e importar o CSV das senhas?","Vértice · Brave",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes){backupTab=1;Go("Backup");LaunchBrave(true);}
  }
 }

 void SettingsLink(string icon,string name,string uri){
  Add(Pill(icon,name,()=>{if(testing)return;try{Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});}catch{Info("Não foi possível abrir este painel do Windows.");}}));
 }
 void IconWindow(){base.Icon=Brand.Logo();}
 void Maximize(){WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;}

 int backupTab;
 bool backupBusy;
 string transferTip="",gameTip="",braveTip="";
 Transfer imported;
 GameScan detected,restorePreview;
 string destination="",restoreSource="";
 static WrapPanel Strip(params Button[] buttons){
  var wrap=new WrapPanel();
  foreach(var b in buttons)wrap.Children.Add(Gap(b,0,9,5));return wrap;
 }
 void BackupCard(string icon,string title,string details,params Button[] buttons){
  var block=Stack(Horizontal(Sym(icon,Blue,19),Txt(title,17,White,true)),Gap(Txt(details,14,Soft),7));
  if(buttons.Length>0)block.Children.Add(Gap(Strip(buttons),14));
  Add(Box(block,Card,18,15),14);
 }
 static string ProfileList(Transfer profile){
  return string.Join("\n",new[]{
   profile.Apps.Count==0?"":"Programas  ·  "+string.Join(", ",profile.Apps.OrderBy(p=>p.Name).Select(p=>p.Name)),
   profile.Options.Count==0?"":"Ajustes  ·  "+string.Join(", ",profile.Options.OrderBy(i=>i).Select(i=>Engine.Items[i].Title))
  }.Where(x=>x.Length>0));
 }
 void SaveKit(Transfer kit){
  if(testing)return;
  try{
   var dialog=new Microsoft.Win32.SaveFileDialog{Filter="Perfil do PC|*.vtxpc",FileName="Vertice-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".vtxpc",DefaultExt=".vtxpc",OverwritePrompt=false};
   if(dialog.ShowDialog(this)!=true)return;
   Transfer.SaveNew(dialog.FileName,kit.Encode());
   if(Transfer.Read(dialog.FileName).Encode()!=kit.Encode())throw new IOException();
   transferTip="Perfil salvo e conferido. Guarde uma cópia fora da unidade que será formatada.";
  }catch{transferTip="Não foi possível salvar e verificar o perfil. Use um nome novo em uma unidade local gravável.";}
  Go("Backup");
 }
 void LoadKit(){
  if(testing)return;
  try{
   var dialog=new Microsoft.Win32.OpenFileDialog{Filter="Perfil do PC|*.vtxpc",Multiselect=false};
   if(dialog.ShowDialog(this)!=true)return;
   imported=Transfer.Read(dialog.FileName);transferTip="Perfil lido. Escolha uma seção abaixo para revisar.";
  }catch{imported=null;transferTip="Perfil inválido ou indisponível. Use um .vtxpc criado pelo Vértice.";}
  Go("Backup");
 }
 void BravePanel(){
  bool present=BraveBridge.Locate()!=null;
  if(braveTip!="")Add(Txt(braveTip,14,Blue,true));
  string sv=Recovery23.PasswordFolder;
  Add(ItemRow("Pasta do CSV",sv==""?"Escolha onde está o arquivo exportado com as senhas.":sv,Horizontal(Light(sv==""?"Escolher":"Trocar",PickSv),Gap(Enable(Pill("shield-check","Conferir",CheckBrave23),!braveWaiting&&sv!=""),0,0,0,8)),"package-open"));
  if(!present)Add(Strip(Pill("package","Ir ao catálogo",()=>OpenTab(0),true)));
  BackupCard("shield-check","Importar no Brave",present?
   "Confira o perfil e o endereço brave://password-manager/settings. Se necessário, clique em Importar senhas e escolha o CSV.":
   "Instale o Brave para criar ou restaurar uma cópia. O Vértice oferece este atalho ao finalizar a instalação.",
   Enable(Pill("settings","Iniciar importação",()=>LaunchBrave(true),true),present&&!braveWaiting),Enable(Pill("package-open","Abrir pasta",OpenSV),sv!=""),Enable(Light("Copiar pasta",CopySv),sv!=""),Light("Copiar endereço interno",CopyBraveAddress));
  BackupCard("layers","Favoritos","No gerenciador de favoritos, abra o menu de três pontos e escolha exportar ou importar um arquivo HTML.",
   Enable(Pill("package-open","Abrir favoritos",()=>LaunchBrave(false)),present));
  Add(Box(Stack(Txt("Proteja o CSV",15,"FFD28D",true),Gap(Txt("As senhas ficam legíveis nesse arquivo. Use uma unidade criptografada. A conferência opcional lê somente o cabeçalho do CSV. Para criar uma cópia, use Exportar senhas no gerenciador.",14,Soft),6)),"221F22"));
  Info("Se o navegador abrir uma aba vazia, use Copiar endereço interno e cole na barra do perfil correto. O arquivo é selecionado no próprio Brave.");
 }
 void LaunchBrave(bool passwords){
  if(testing)return;
  if(passwords){GuidedBrave();return;}
  try{BraveBridge.Open(passwords);braveTip="Abertura solicitada. Confira o perfil e finalize no Brave.";}
  catch{braveTip="Não consegui confirmar a assinatura ou abrir o Brave. Use o endereço indicado abaixo no navegador.";}
  if(page=="Backup")Go(page);
 }
 void GamesPanel(){
  bool available=File.Exists(Saves.Exe);
  if(gameTip!="")Add(Box(Txt(gameTip,14,White,true),"10233A",14));
  if(!available){
   BackupCard("gamepad-2","Ludusavi   ·   0.31.0","Baixe a ferramenta oficial do GitHub para localizar saves e configurações de jogos. O Vértice confere o SHA-256 antes de usar o programa.",
    Enable(Pill("package-open","Preparar Ludusavi",()=>GameOperation("Baixando e verificando…",async ()=>{
     await Task.Run(()=>Saves.Install());gameTip="Ludusavi verificado. Escolha uma pasta de destino.";
    }),true),!backupBusy));
  }
  bool ready=available&&!backupBusy;
  BackupCard("hard-drive","Criar backup",detected==null?"Feche os jogos e escolha uma unidade que será preservada. A prévia consulta a lista de jogos do Ludusavi na internet e procura dados locais.":destination+"\n"+GameList(detected),
   Enable(Pill("search","Localizar jogos",FindGames,available&&detected==null),ready),
   Enable(Pill("package","Criar cópia",BackupGames,detected!=null&&detected.Titles.Length>0),ready&&detected!=null&&detected.Titles.Length>0));
  BackupCard("history","Restaurar saves",restorePreview==null?"Selecione uma cópia do Vértice. Confira os jogos antes de abrir a restauração no Ludusavi.":restoreSource+"\n"+GameList(restorePreview),
   Enable(Pill("shield-check","Verificar cópia",CheckGames),ready),
   Enable(Pill("undo-2","Restaurar…",RestoreGames,restorePreview!=null),ready&&restorePreview!=null));
  Info("Use apenas cópias próprias. A verificação detecta alterações nos arquivos, mas não comprova a origem. A sincronização do Ludusavi fica desativada nas operações do Vértice.");
 }
 static string GameList(GameScan scan)=>scan.Summary+(scan.Titles.Length==0?"":"\n"+string.Join("  ·  ",scan.Titles));
 string PickDirectory(string title){
  if(testing||backupBusy)return null;
  try{
   using(var dialog=new System.Windows.Forms.FolderBrowserDialog{Description=title,ShowNewFolderButton=true}){
    if(dialog.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return null;
    Saves.CheckLocation(dialog.SelectedPath);return dialog.SelectedPath;
   }
  }catch{gameTip="Escolha uma pasta local ou USB, sem atalhos de diretório.";Go("Backup");return null;}
 }
 static string GameFolder(string path,string prefix)=>Path.Combine(path,prefix+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,8));
 async void GameOperation(string status,Func<Task> job){
  if(testing||backupBusy)return;
  backupBusy=true;gameTip=status;
  try{
   if(page=="Backup")Go(page);
   await job();
  }catch(InvalidDataException){gameTip="Verificação recusada. Confira a versão do Ludusavi, a integridade e a pasta da cópia. Nenhuma restauração foi iniciada.";}
  catch(TimeoutException){gameTip="A operação ultrapassou 30 minutos. Ignore pastas incompletas e tente novamente em outra unidade.";}
  catch(UnauthorizedAccessException){gameTip="Sem acesso à pasta. Escolha uma unidade gravável.";}
  catch{gameTip="A operação não terminou. Confira a conexão, o espaço e as permissões. Uma pasta sem verificação pode estar incompleta.";}
  finally{backupBusy=false;if(!closed&&page=="Backup")Go(page);}
 }
 void FindGames(){
  var root=PickDirectory("Onde guardar a nova cópia?");if(root==null)return;
  destination=GameFolder(root,"Saves-");detected=null;
  GameOperation("Procurando saves e configurações…",async ()=>{
   detected=await Task.Run(()=>Saves.Scan(Saves.Exe,Saves.Config,destination,true));
   gameTip=detected.Titles.Length>0?"Confira os jogos e o destino antes de criar a cópia.":"Nenhum save reconhecido. Verifique as pastas dos seus jogos.";
  });
 }
 void BackupGames(){
  if(detected==null||backupBusy||testing)return;
  var scan=detected;string path=destination;detected=null;
  GameOperation("Copiando e verificando os arquivos…",async ()=>{
   var result=await Task.Run(()=>Saves.Create(Saves.Exe,Saves.Config,path,scan));
   gameTip="Cópia conferida   ·   "+result.Summary+"\n"+path;
  });
 }
 void CheckGames(){
  string path=PickDirectory("Escolha a pasta que contém vertice.sha256");if(path==null)return;
  restoreSource=path;restorePreview=null;
  GameOperation("Conferindo a cópia e os jogos disponíveis…",async ()=>{
   restorePreview=await Task.Run(()=>{
    if(!Saves.Validate(path))throw new InvalidDataException();
    var scan=Saves.PreviewRestore(Saves.Exe,Saves.Config,path);
    if(scan.Titles.Length==0)throw new InvalidDataException();
    return scan;
   });
   gameTip="Cópia conferida. Feche os jogos antes de continuar.";
  });
 }
 void RestoreGames(){
  if(restorePreview==null||testing||backupBusy)return;
  string sourcePath=restoreSource;
  if(MessageBox.Show(this,"Antes de abrir o Ludusavi, o Vértice consultará a lista online e tentará salvar os jogos detectados na pasta ao lado do backup. Dados não detectados ficam fora da cópia. Continuar?","Cópia preventiva",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  restorePreview=null;
  GameOperation("Verificando os saves atuais e preparando a cópia preventiva…",async ()=>{
   string safe=GameFolder(Directory.GetParent(sourcePath).FullName,"Antes-da-restauracao-");
   var current=await Task.Run(()=>{
    if(!Saves.Validate(sourcePath))throw new InvalidDataException();
    var preview=Saves.Scan(Saves.Exe,Saves.Config,safe,true);
    return preview.Titles.Length==0?preview:Saves.Create(Saves.Exe,Saves.Config,safe,preview);
   });
   string note=current.Titles.Length==0?"Nenhum save atual reconhecido. Não foi criada uma cópia preventiva.":"Cópia preventiva conferida   ·   "+current.Summary+"\n"+safe;
   gameTip=note;
   if(MessageBox.Show(this,note+"\n\nConfira se há outros saves a preservar. Na aba Restaurar do Ludusavi, verifique a pasta e faça uma prévia antes de substituir dados. Abrir agora?","Restauração assistida",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   await Task.Run(()=>Saves.OpenRestore(sourcePath));
   gameTip=note+"\nFinalize a restauração no Ludusavi. Confira o destino de cada jogo.";
  });
 }

 readonly HashSet<string> selected=new HashSet<string>();
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int GetPackagesByPackageFamily(string family,ref uint count,IntPtr names,ref uint length,IntPtr buffer);
 int serviceTab,cleanTab;
 bool serviceBusy,showUnavailable;
 string careNote="",cleanNote="";
 readonly HashSet<int> cleanup=new HashSet<int>();
#if PREVIEW
#endif
}
class Entry {
 // Um erro nunca mais fecha o programa em silêncio: fica registrado e a pessoa é avisada, uma vez por motivo.
 static string ErrorFile=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Vertice","erro.log");
 static readonly HashSet<string> told=new HashSet<string>();
 static bool Note(Exception e){
  if(e==null)return false;bool first;lock(told)first=told.Add(e.GetType().Name+e.StackTrace);if(!first)return false;
  try{Directory.CreateDirectory(Path.GetDirectoryName(ErrorFile));if(File.Exists(ErrorFile)&&new FileInfo(ErrorFile).Length>200000)File.Delete(ErrorFile);File.AppendAllText(ErrorFile,DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss")+"   Vértice "+Build.Version+"\r\n"+e+"\r\n\r\n");}catch{}return true;
 }
#if PREVIEW
 // Abre o programa do jeito normal, com leituras reais, passa por todas as telas e fecha.
 static void TestStart(){
  Exception bad=null;var app=new Application();app.DispatcherUnhandledException+=(s,e)=>{bad=bad??e.Exception;e.Handled=true;};
  AppDomain.CurrentDomain.UnhandledException+=(s,e)=>Console.WriteLine("ERRO FATAL "+e.ExceptionObject);
  using(var guard=new System.Threading.Timer(_=>{Console.WriteLine("ERRO a abertura normal travou");Environment.Exit(5);},null,120000,-1)){System.Threading.SynchronizationContext.SetSynchronizationContext(null);var main=new Shell();main.Walk();app.Run(main);}if(bad!=null){Console.WriteLine(bad);Environment.Exit(4);}Console.WriteLine("abertura normal OK");
 }
#endif
 [STAThread] public static void Main(){
  CultureInfo.CurrentCulture=Logic.Pt;ServicePointManager.SecurityProtocol=SecurityProtocolType.SystemDefault;
#if !PREVIEW && !CHECK
  string[] a=Environment.GetCommandLineArgs().Skip(1).ToArray();if(a.Length==1&&a[0]=="--teste-isolado"){try{MessageBox.Show(new Shell(true).TestIsolated(),"Vértice "+Build.Version+" • Teste local");}catch{Environment.ExitCode=3;MessageBox.Show("Não foi possível iniciar o teste local.","Vértice");}return;}bool restoreQueue=a.Length==1&&a[0]=="--retomar-fila";if(a.Length>0&&!restoreQueue){try{if(a[0]=="--ajustes"){Environment.ExitCode=Ry.Host(a);return;}if(a[0]=="--dns-v2"){Environment.ExitCode=NetChange.Apply(a);return;}if(a[0]=="--sensores"){Environment.ExitCode=SenseHost.Run(a);return;} }catch{Environment.ExitCode=8;}return;}
#endif
#if PREVIEW
  Brand.Icon("work/v"+Build.Tag+".ico");new Shell(true).TestLayout();TestStart();
#else
  AppDomain.CurrentDomain.UnhandledException+=(s,e)=>Note(e.ExceptionObject as Exception);
  try{var app=new Application();app.DispatcherUnhandledException+=(s,e)=>{e.Handled=true;if(Note(e.Exception))MessageBox.Show("Algo deu errado, mas o Vértice continua aberto.\n\n"+e.Exception.GetBaseException().Message+"\n\nDetalhes em "+ErrorFile,"Vértice");};var main=new Shell();
#if !CHECK
   main.ResumeRequested=restoreQueue;
#endif
   app.Run(main);}catch(Exception e){Note(e);MessageBox.Show("O Vértice não conseguiu continuar. Confira se o .NET Framework 4.8 está disponível. Código: "+e.HResult.ToString("X8"),"Vértice");}
#endif
 }
}

static class Thermal {
 public static int? Smart(byte[] a){if(a==null||a.Length<362)return null;for(int i=2;i+11<362;i+=12)if(a[i]==194&&a[i+5]>0&&a[i+5]<=125)return a[i+5];return null;}
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr sa,uint type,uint attrs,IntPtr template);
 [DllImport("kernel32.dll",SetLastError=true)]
 static extern bool DeviceIoControl(Microsoft.Win32.SafeHandles.SafeFileHandle file,uint code,byte[] query,int len,[Out] byte[] result,int size,out int count,IntPtr unused);

 public static int? DecodeNvme(byte[] data,int count){
  if(data==null||count<560||count>data.Length||BitConverter.ToUInt32(data,0)!=48||BitConverter.ToUInt32(data,4)<48)return null;
  if(BitConverter.ToUInt32(data,8)!=3||BitConverter.ToUInt32(data,12)!=2||BitConverter.ToUInt32(data,16)!=2)return null;
  uint off=BitConverter.ToUInt32(data,24),len=BitConverter.ToUInt32(data,28);
  if(off<40||off>count-520||len<512||len>count-8-off)return null;
  int kelvin=BitConverter.ToUInt16(data,(int)off+9);if(kelvin<274||kelvin>398)return null;
  return kelvin-273;
 }
 static int? ReadNvme(Microsoft.Win32.SafeHandles.SafeFileHandle f){
  var q=new byte[560];q[0]=50;q[8]=3;q[12]=2;q[16]=2;q[24]=40;q[29]=2;
  var data=new byte[560];int count;
  if(!DeviceIoControl(f,0x002D1400,q,q.Length,data,data.Length,out count,IntPtr.Zero))return null;
  return DecodeNvme(data,count);
 }
 public static int? Decode(byte[] data,int count){
  if(data==null||count<40||count>data.Length||BitConverter.ToUInt32(data,0)<40||BitConverter.ToUInt32(data,4)<40)return null;
  int n=BitConverter.ToUInt16(data,12);if(n<1||n>(count-24)/16||BitConverter.ToUInt32(data,4)<24+16*n)return null;
  for(int i=0;i<n;i++){
   short t=BitConverter.ToInt16(data,26+i*16);
   if(t>0&&t<=125)return t;
  }
  return null;
 }
 public static int? Of(int disk){
  using(var f=CreateFile(@"\\.\PhysicalDrive"+disk,0,3,IntPtr.Zero,3,0,IntPtr.Zero)){
   if(f.IsInvalid)return null;byte[] q=new byte[12],buf=new byte[4096];q[0]=52;int n;
   int? t=DeviceIoControl(f,0x002D1400,q,q.Length,buf,buf.Length,out n,IntPtr.Zero)?Decode(buf,n):null;return t??ReadNvme(f);
  }
 }
}

static class NetChange{
 public static readonly string[] Names={"Automático (DHCP)","Cloudflare","Google","Quad9","OpenDNS","AdGuard","CleanBrowsing · Família","CleanBrowsing · Adultos","CleanBrowsing · Segurança","Cloudflare · Malware","Cloudflare · Família"};
 public static readonly string[] Servers={"","1.1.1.1,1.0.0.1","8.8.8.8,8.8.4.4","9.9.9.9,149.112.112.112","208.67.222.222,208.67.220.220","94.140.14.14,94.140.15.15","185.228.168.168,185.228.169.168","185.228.168.10,185.228.169.11","185.228.168.9,185.228.169.9","1.1.1.2,1.0.0.2","1.1.1.3,1.0.0.3"};
 public static string Canonical(string raw){
  if(raw==null||raw.Length>256||raw.Any(char.IsControl))return null;
  if(raw.Trim()=="")return "";
  var parts=raw.Split(new[]{',',' '},StringSplitOptions.RemoveEmptyEntries);
  if(parts.Length<1||parts.Length>8)return null;
  foreach(var x in parts){IPAddress ip;if(!IPAddress.TryParse(x,out ip)||ip.AddressFamily!=System.Net.Sockets.AddressFamily.InterNetwork||ip.ToString()!=x||ip.Equals(IPAddress.Any)||ip.Equals(IPAddress.Broadcast))return null;}
  return string.Join(",",parts);
 }
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct Config{public uint version;public ulong flags;public IntPtr domain;[MarshalAs(UnmanagedType.LPWStr)]public string servers;public IntPtr suffix;public uint reg,regName,llmnr,query;public IntPtr profile;}
 [DllImport("iphlpapi.dll",ExactSpelling=true)]
 [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
 static extern uint SetInterfaceDnsSettings(Guid id,ref Config settings);
 public static NetworkInterface[] Interfaces(){
  try{return NetworkInterface.GetAllNetworkInterfaces().Where(x=>(x.NetworkInterfaceType==NetworkInterfaceType.Ethernet||x.NetworkInterfaceType==NetworkInterfaceType.Wireless80211)&&Guid.TryParse(x.Id,out _)&&x.Supports(NetworkInterfaceComponent.IPv4)).OrderByDescending(x=>x.OperationalStatus==OperationalStatus.Up).ToArray();}catch{return new NetworkInterface[0];}
 }
 public static string Read(Guid id){
  try{using(var k=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\"+id.ToString("B"))){
   if(k==null)return null;return Canonical(k.GetValue("NameServer","",RegistryValueOptions.DoNotExpandEnvironmentNames) as string);
  }}catch{return null;}
 }
 public static string Show(string s)=>s==null?"Indisponível":s==""?"Automático (DHCP)":s.Replace(",", "   ·   ");
 public static string FileFor(Guid id)=>System.IO.Path.Combine(Setup.Root,"dns-"+id.ToString("N")+".v2");
 public static string[] Backup(Guid id){
  var f=FileFor(id);if(!File.Exists(f))return null;
  if(new FileInfo(f).Length>1024||(File.GetAttributes(f)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
  var a=File.ReadAllText(f).Split('|');if(a.Length!=3||a[0]!=id.ToString("N")||Canonical(a[1])!=a[1]||!Servers.Contains(a[2]))throw new InvalidDataException();
  return a;
 }
 public static void Save(Guid id,string old,string next){
  if(Canonical(old)!=old||!Servers.Contains(next)||old==next)throw new InvalidDataException();
  Directory.CreateDirectory(Setup.Root);
  using(var f=new FileStream(FileFor(id),FileMode.CreateNew,FileAccess.Write,FileShare.None)){
   var data=Encoding.ASCII.GetBytes(id.ToString("N")+"|"+old+"|"+next);f.Write(data,0,data.Length);f.Flush(true);
  }
 }
 public static int Apply(string[] a){
  Guid id;if(a.Length!=4||!Guid.TryParseExact(a[1],"N",out id))return 2;
  var old=a[2]=="auto"?"":a[2];var next=a[3]=="auto"?"":a[3];
  if(Canonical(old)!=old||Canonical(next)!=next||(!Servers.Contains(next)&&!Servers.Contains(old))||old==next||!Interfaces().Any(x=>Guid.Parse(x.Id)==id)||Read(id)!=old)return 3;
  if(Read(id)!=old)return 3;
  var c=new Config{version=1,flags=2,servers=next};
  return SetInterfaceDnsSettings(id,ref c)==0?0:5;
 }
}
sealed class StartupEntry{
 const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run", Approved=@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run",Saved=@"Software\Vertice\InicioV2";
 public string Name; public bool User,Enabled,Can,Undo;
 public static bool Valid(string s)=>!string.IsNullOrWhiteSpace(s)&&s.Length<255&&!s.Any(char.IsControl);
 static byte[] Bytes(string name){
  using(var k=Registry.CurrentUser.OpenSubKey(Approved)){var x=k?.GetValue(name);return x==null?new byte[0]:x as byte[];}
 }
 static bool Ok(byte[] a)=>a!=null&&(a.Length==0||a.Length==12&&(BitConverter.ToInt32(a,0)==2||BitConverter.ToInt32(a,0)==3));
 static string Fingerprint(string s){using(var h=System.Security.Cryptography.SHA256.Create())return Convert.ToBase64String(h.ComputeHash(Encoding.Unicode.GetBytes(s)));}
 static string Target(string name){
  using(var k=Registry.CurrentUser.OpenSubKey(RunKey))return k?.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
 }
 public static List<StartupEntry> List(){
  var result=new List<StartupEntry>();
  foreach(var root in new[]{Registry.CurrentUser,Registry.LocalMachine})try{
   using(var k=root.OpenSubKey(RunKey))using(var stored=Registry.CurrentUser.OpenSubKey(Saved)){
    if(k==null)continue;
    foreach(var n in k.GetValueNames().Where(Valid)){
     bool user=root==Registry.CurrentUser;var a=user?Bytes(n):null;
     result.Add(new StartupEntry{Name=n,User=user,Can=user&&Ok(a)&&!string.IsNullOrWhiteSpace(Target(n)),Enabled=user&&Ok(a)&&(a.Length==0||a[0]==2),Undo=user&&stored?.GetValue(n)!=null});
    }
   }
  }catch{}
  return result.OrderBy(x=>x.Name).ToList();
 }
 public void Change(){
  if(!User||!Can||!Valid(Name))throw new InvalidDataException();
  string target=Target(Name);var a=Bytes(Name);
  if(string.IsNullOrWhiteSpace(target)||!Ok(a)||(a.Length==0||a[0]==2)!=Enabled)throw new InvalidDataException();
  using(var backup=Registry.CurrentUser.CreateSubKey(Saved))using(var key=Registry.CurrentUser.CreateSubKey(Approved)){
   var old=backup.GetValue(Name) as string;string hash=Fingerprint(target);byte[] next;
   if(Undo){
    var pair=(old??"").Split('|');
    if(pair.Length!=3||pair[0]!=hash||(pair[2]!=Convert.ToBase64String(a)&&pair[1]!=Convert.ToBase64String(a)))throw new InvalidDataException();
    next=Convert.FromBase64String(pair[1]);if(!Ok(next))throw new InvalidDataException();
   }else{
    if(backup.GetValue(Name)!=null)throw new InvalidDataException();
    next=new byte[12];next[0]=(byte)(Enabled?3:2);if(Enabled)BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()).CopyTo(next,4);
    backup.SetValue(Name,hash+"|"+Convert.ToBase64String(a)+"|"+Convert.ToBase64String(next),RegistryValueKind.String);backup.Flush();
   }
   if(Target(Name)!=target||!a.SequenceEqual(Bytes(Name)))throw new IOException();
   if(next.Length==0)key.DeleteValue(Name,false);else key.SetValue(Name,next,RegistryValueKind.Binary);
   key.Flush();if(!next.SequenceEqual(Bytes(Name)))throw new IOException();
   if(Undo)backup.DeleteValue(Name);
  }
 }
}

static class TuneMap {
 public static readonly string[] Ids={"UsbPowerSaving",
"PowerThrottling",
"MenuShowDelay",
"MouseHoverTime",
"KeyboardLatency",
"MouseAcceleration",
"AutoComplete",
"WindowShake",
"GlobalTimerResolution",
"HPET",
"DynamicTick",
"SysMain",
"Prefetch",
"LargeSystemCache",
"NDU",
"PageFileEncryption",
"GamingMode",
"FullscreenOptimizations",
"GpuDriverTweaks",
"SystemProfile",
"OptimizeNTFS",
"PrioritizeForegroundApplications",
"LowDiskSpaceChecks",
"FileExtensionsAndHiddenFiles",
"LinkResolve",
"BackgroundApps",
"CrashDump",
"RemoteAssistance",
"RemoteRegistry",
"ServiceHostSplitting",
"TaskTimeouts",
"ServiceTimeouts",
"CopyMoveContextMenu",
"WPBT",
"LegacyBootMenu",
"SystemRestore",
"Cortana",
"StoreUpdates",
"SmartScreen",
"Drivers",
"AdvertisingID",
"BluetoothAdvertising",
"NewsAndInterests",
"SpotlightFeatures",
"TailoredExperiences",
"CloudOptimizedContent",
"FeedbackNotifications",
"TelemetryServices",
"EdgeTelemetry",
"VisualStudioTelemetry",
"NvidiaTelemetry",
"ChromeTelemetry",
"FirefoxTelemetry",
"DiagnosticsToast",
"HandwritingDataSharing",
"TextInputDataCollection",
"InputPersonalization",
"OnlineSpeechPrivacy",
"SafeSearchMode",
"ClipboardSync",
"MessageSync",
"SettingSync",
"Cdp",
"LocationFeatures",
"Biometrics",
"FindMyDevice",
"VoiceActivation",
"AutomaticRestartSignOn",
"SMBv1",
"SMBv2",
"WiFiSense",
"WebSearchResults",
"AppLaunchTracking",
"TimelineHistory",
"WindowsTransparency",
"WindowsDarkMode",
"VerboseLogon",
"HomeGroup",
"PrintService",
"CompatibilityAssistant",
"Search",
"FaxService",
"InsiderService",
"Hibernation",
"StickyKeys",
"WindowsInk",
"SpellingAndTypingFeatures",
"CloudClipboard",
"QuickAccessHistory",
"MyPeople",
"CastToDevice",
"ErrorReporting",
"GameBar",
"LockScreenNotifications",
"ToastNotifications",
"NotificationCenter",
"SuggestedActions",
"ClassicContextMenu",
"RecommendedSectionStartMenu",
"TaskbarToLeft",
"SnapAssist",
"Widgets",
"Chat",
"FilesCompactMode",
"EndTask",
"Stickers",
"CoPilotAI",
"WindowsRecall",
"WindowsAI",
"EdgeDiscoverBar",
"VBS",
"TakeOwnership",
"OpenCmdHere",
"CopyFilePath"};
 public static readonly string[] Names={"Economia de energia USB",
"Limitação de energia",
"Abertura dos menus",
"Resposta ao passar o mouse",
"Repetição do teclado",
"Aceleração do mouse",
"Preenchimento automático",
"Agitar janela",
"Resolução do temporizador",
"Temporizador HPET",
"Clock dinâmico",
"SysMain",
"Pré-carregamento",
"Cache do sistema",
"Monitor de uso da rede",
"Criptografia da memória virtual",
"Modo Jogo",
"Otimizações de tela cheia",
"Driver gráfico",
"Perfil multimídia",
"Sistema de arquivos NTFS",
"Prioridade da janela ativa",
"Alertas de pouco espaço",
"Extensões e arquivos ocultos",
"Resolução de atalhos",
"Apps em segundo plano",
"Registro de falhas",
"Assistência remota",
"Registro remoto",
"Agrupamento de serviços",
"Espera de tarefas",
"Espera de serviços",
"Copiar e mover no menu",
"Tabela WPBT",
"Menu de boot antigo",
"Restauração do sistema",
"Cortana",
"Atualizações da loja",
"SmartScreen",
"Drivers pelo Windows Update",
"ID de publicidade",
"Anúncios via Bluetooth",
"Notícias e interesses",
"Destaques do Windows",
"Experiências personalizadas",
"Conteúdo sugerido na nuvem",
"Pedidos de avaliação",
"Serviços de telemetria",
"Diagnósticos do Edge",
"Diagnósticos do Visual Studio",
"Diagnósticos NVIDIA",
"Diagnósticos do Chrome",
"Diagnósticos do Firefox",
"Avisos de diagnóstico",
"Compartilhar escrita à mão",
"Coleta de digitação",
"Dicionário pessoal",
"Voz online",
"Filtro de busca",
"Sincronizar área de transferência",
"Sincronizar mensagens",
"Sincronizar preferências",
"Dispositivos conectados",
"Localização",
"Biometria",
"Encontre meu dispositivo",
"Ativação por voz",
"Login após reiniciar",
"Compartilhamento SMBv1",
"Compartilhamento SMBv2",
"Sensor de Wi-Fi",
"Resultados da web",
"Rastreio de abertura de apps",
"Histórico de atividades",
"Transparência",
"Tema escuro",
"Detalhes no login",
"Grupo doméstico",
"Impressão",
"Assistente de compatibilidade",
"Indexação da pesquisa",
"Fax",
"Windows Insider",
"Hibernação",
"Teclas de aderência",
"Windows Ink",
"Correção e digitação",
"Área de transferência na nuvem",
"Histórico do acesso rápido",
"Pessoas",
"Transmitir para dispositivo",
"Relatório de erros",
"Game Bar",
"Alertas na tela de bloqueio",
"Notificações rápidas",
"Central de notificações",
"Ações sugeridas",
"Menu de contexto clássico",
"Recomendações no Iniciar",
"Barra de tarefas à esquerda",
"Organizar janelas",
"Widgets",
"Chat",
"Explorador compacto",
"Finalizar tarefa no menu",
"Adesivos",
"Copilot",
"Recall",
"Recursos de IA",
"Barra lateral do Edge",
"Segurança por virtualização",
"Assumir propriedade",
"Terminal nesta pasta",
"Copiar caminho"};
 public const string License=@"                    GNU AFFERO GENERAL PUBLIC LICENSE
                       Version 3, 19 November 2007

 Copyright (C) 2007 Free Software Foundation, Inc. <https://fsf.org/>
 Everyone is permitted to copy and distribute verbatim copies
 of this license document, but changing it is not allowed.

                            Preamble

  The GNU Affero General Public License is a free, copyleft license for
software and other kinds of works, specifically designed to ensure
cooperation with the community in the case of network server software.

  The licenses for most software and other practical works are designed
to take away your freedom to share and change the works.  By contrast,
our General Public Licenses are intended to guarantee your freedom to
share and change all versions of a program--to make sure it remains free
software for all its users.

  When we speak of free software, we are referring to freedom, not
price.  Our General Public Licenses are designed to make sure that you
have the freedom to distribute copies of free software (and charge for
them if you wish), that you receive source code or can get it if you
want it, that you can change the software or use pieces of it in new
free programs, and that you know you can do these things.

  Developers that use our General Public Licenses protect your rights
with two steps: (1) assert copyright on the software, and (2) offer
you this License which gives you legal permission to copy, distribute
and/or modify the software.

  A secondary benefit of defending all users' freedom is that
improvements made in alternate versions of the program, if they
receive widespread use, become available for other developers to
incorporate.  Many developers of free software are heartened and
encouraged by the resulting cooperation.  However, in the case of
software used on network servers, this result may fail to come about.
The GNU General Public License permits making a modified version and
letting the public access it on a server without ever releasing its
source code to the public.

  The GNU Affero General Public License is designed specifically to
ensure that, in such cases, the modified source code becomes available
to the community.  It requires the operator of a network server to
provide the source code of the modified version running there to the
users of that server.  Therefore, public use of a modified version, on
a publicly accessible server, gives the public access to the source
code of the modified version.

  An older license, called the Affero General Public License and
published by Affero, was designed to accomplish similar goals.  This is
a different license, not a version of the Affero GPL, but Affero has
released a new version of the Affero GPL which permits relicensing under
this license.

  The precise terms and conditions for copying, distribution and
modification follow.

                       TERMS AND CONDITIONS

  0. Definitions.

  ""This License"" refers to version 3 of the GNU Affero General Public License.

  ""Copyright"" also means copyright-like laws that apply to other kinds of
works, such as semiconductor masks.

  ""The Program"" refers to any copyrightable work licensed under this
License.  Each licensee is addressed as ""you"".  ""Licensees"" and
""recipients"" may be individuals or organizations.

  To ""modify"" a work means to copy from or adapt all or part of the work
in a fashion requiring copyright permission, other than the making of an
exact copy.  The resulting work is called a ""modified version"" of the
earlier work or a work ""based on"" the earlier work.

  A ""covered work"" means either the unmodified Program or a work based
on the Program.

  To ""propagate"" a work means to do anything with it that, without
permission, would make you directly or secondarily liable for
infringement under applicable copyright law, except executing it on a
computer or modifying a private copy.  Propagation includes copying,
distribution (with or without modification), making available to the
public, and in some countries other activities as well.

  To ""convey"" a work means any kind of propagation that enables other
parties to make or receive copies.  Mere interaction with a user through
a computer network, with no transfer of a copy, is not conveying.

  An interactive user interface displays ""Appropriate Legal Notices""
to the extent that it includes a convenient and prominently visible
feature that (1) displays an appropriate copyright notice, and (2)
tells the user that there is no warranty for the work (except to the
extent that warranties are provided), that licensees may convey the
work under this License, and how to view a copy of this License.  If
the interface presents a list of user commands or options, such as a
menu, a prominent item in the list meets this criterion.

  1. Source Code.

  The ""source code"" for a work means the preferred form of the work
for making modifications to it.  ""Object code"" means any non-source
form of a work.

  A ""Standard Interface"" means an interface that either is an official
standard defined by a recognized standards body, or, in the case of
interfaces specified for a particular programming language, one that
is widely used among developers working in that language.

  The ""System Libraries"" of an executable work include anything, other
than the work as a whole, that (a) is included in the normal form of
packaging a Major Component, but which is not part of that Major
Component, and (b) serves only to enable use of the work with that
Major Component, or to implement a Standard Interface for which an
implementation is available to the public in source code form.  A
""Major Component"", in this context, means a major essential component
(kernel, window system, and so on) of the specific operating system
(if any) on which the executable work runs, or a compiler used to
produce the work, or an object code interpreter used to run it.

  The ""Corresponding Source"" for a work in object code form means all
the source code needed to generate, install, and (for an executable
work) run the object code and to modify the work, including scripts to
control those activities.  However, it does not include the work's
System Libraries, or general-purpose tools or generally available free
programs which are used unmodified in performing those activities but
which are not part of the work.  For example, Corresponding Source
includes interface definition files associated with source files for
the work, and the source code for shared libraries and dynamically
linked subprograms that the work is specifically designed to require,
such as by intimate data communication or control flow between those
subprograms and other parts of the work.

  The Corresponding Source need not include anything that users
can regenerate automatically from other parts of the Corresponding
Source.

  The Corresponding Source for a work in source code form is that
same work.

  2. Basic Permissions.

  All rights granted under this License are granted for the term of
copyright on the Program, and are irrevocable provided the stated
conditions are met.  This License explicitly affirms your unlimited
permission to run the unmodified Program.  The output from running a
covered work is covered by this License only if the output, given its
content, constitutes a covered work.  This License acknowledges your
rights of fair use or other equivalent, as provided by copyright law.

  You may make, run and propagate covered works that you do not
convey, without conditions so long as your license otherwise remains
in force.  You may convey covered works to others for the sole purpose
of having them make modifications exclusively for you, or provide you
with facilities for running those works, provided that you comply with
the terms of this License in conveying all material for which you do
not control copyright.  Those thus making or running the covered works
for you must do so exclusively on your behalf, under your direction
and control, on terms that prohibit them from making any copies of
your copyrighted material outside their relationship with you.

  Conveying under any other circumstances is permitted solely under
the conditions stated below.  Sublicensing is not allowed; section 10
makes it unnecessary.

  3. Protecting Users' Legal Rights From Anti-Circumvention Law.

  No covered work shall be deemed part of an effective technological
measure under any applicable law fulfilling obligations under article
11 of the WIPO copyright treaty adopted on 20 December 1996, or
similar laws prohibiting or restricting circumvention of such
measures.

  When you convey a covered work, you waive any legal power to forbid
circumvention of technological measures to the extent such circumvention
is effected by exercising rights under this License with respect to
the covered work, and you disclaim any intention to limit operation or
modification of the work as a means of enforcing, against the work's
users, your or third parties' legal rights to forbid circumvention of
technological measures.

  4. Conveying Verbatim Copies.

  You may convey verbatim copies of the Program's source code as you
receive it, in any medium, provided that you conspicuously and
appropriately publish on each copy an appropriate copyright notice;
keep intact all notices stating that this License and any
non-permissive terms added in accord with section 7 apply to the code;
keep intact all notices of the absence of any warranty; and give all
recipients a copy of this License along with the Program.

  You may charge any price or no price for each copy that you convey,
and you may offer support or warranty protection for a fee.

  5. Conveying Modified Source Versions.

  You may convey a work based on the Program, or the modifications to
produce it from the Program, in the form of source code under the
terms of section 4, provided that you also meet all of these conditions:

    a) The work must carry prominent notices stating that you modified
    it, and giving a relevant date.

    b) The work must carry prominent notices stating that it is
    released under this License and any conditions added under section
    7.  This requirement modifies the requirement in section 4 to
    ""keep intact all notices"".

    c) You must license the entire work, as a whole, under this
    License to anyone who comes into possession of a copy.  This
    License will therefore apply, along with any applicable section 7
    additional terms, to the whole of the work, and all its parts,
    regardless of how they are packaged.  This License gives no
    permission to license the work in any other way, but it does not
    invalidate such permission if you have separately received it.

    d) If the work has interactive user interfaces, each must display
    Appropriate Legal Notices; however, if the Program has interactive
    interfaces that do not display Appropriate Legal Notices, your
    work need not make them do so.

  A compilation of a covered work with other separate and independent
works, which are not by their nature extensions of the covered work,
and which are not combined with it such as to form a larger program,
in or on a volume of a storage or distribution medium, is called an
""aggregate"" if the compilation and its resulting copyright are not
used to limit the access or legal rights of the compilation's users
beyond what the individual works permit.  Inclusion of a covered work
in an aggregate does not cause this License to apply to the other
parts of the aggregate.

  6. Conveying Non-Source Forms.

  You may convey a covered work in object code form under the terms
of sections 4 and 5, provided that you also convey the
machine-readable Corresponding Source under the terms of this License,
in one of these ways:

    a) Convey the object code in, or embodied in, a physical product
    (including a physical distribution medium), accompanied by the
    Corresponding Source fixed on a durable physical medium
    customarily used for software interchange.

    b) Convey the object code in, or embodied in, a physical product
    (including a physical distribution medium), accompanied by a
    written offer, valid for at least three years and valid for as
    long as you offer spare parts or customer support for that product
    model, to give anyone who possesses the object code either (1) a
    copy of the Corresponding Source for all the software in the
    product that is covered by this License, on a durable physical
    medium customarily used for software interchange, for a price no
    more than your reasonable cost of physically performing this
    conveying of source, or (2) access to copy the
    Corresponding Source from a network server at no charge.

    c) Convey individual copies of the object code with a copy of the
    written offer to provide the Corresponding Source.  This
    alternative is allowed only occasionally and noncommercially, and
    only if you received the object code with such an offer, in accord
    with subsection 6b.

    d) Convey the object code by offering access from a designated
    place (gratis or for a charge), and offer equivalent access to the
    Corresponding Source in the same way through the same place at no
    further charge.  You need not require recipients to copy the
    Corresponding Source along with the object code.  If the place to
    copy the object code is a network server, the Corresponding Source
    may be on a different server (operated by you or a third party)
    that supports equivalent copying facilities, provided you maintain
    clear directions next to the object code saying where to find the
    Corresponding Source.  Regardless of what server hosts the
    Corresponding Source, you remain obligated to ensure that it is
    available for as long as needed to satisfy these requirements.

    e) Convey the object code using peer-to-peer transmission, provided
    you inform other peers where the object code and Corresponding
    Source of the work are being offered to the general public at no
    charge under subsection 6d.

  A separable portion of the object code, whose source code is excluded
from the Corresponding Source as a System Library, need not be
included in conveying the object code work.

  A ""User Product"" is either (1) a ""consumer product"", which means any
tangible personal property which is normally used for personal, family,
or household purposes, or (2) anything designed or sold for incorporation
into a dwelling.  In determining whether a product is a consumer product,
doubtful cases shall be resolved in favor of coverage.  For a particular
product received by a particular user, ""normally used"" refers to a
typical or common use of that class of product, regardless of the status
of the particular user or of the way in which the particular user
actually uses, or expects or is expected to use, the product.  A product
is a consumer product regardless of whether the product has substantial
commercial, industrial or non-consumer uses, unless such uses represent
the only significant mode of use of the product.

  ""Installation Information"" for a User Product means any methods,
procedures, authorization keys, or other information required to install
and execute modified versions of a covered work in that User Product from
a modified version of its Corresponding Source.  The information must
suffice to ensure that the continued functioning of the modified object
code is in no case prevented or interfered with solely because
modification has been made.

  If you convey an object code work under this section in, or with, or
specifically for use in, a User Product, and the conveying occurs as
part of a transaction in which the right of possession and use of the
User Product is transferred to the recipient in perpetuity or for a
fixed term (regardless of how the transaction is characterized), the
Corresponding Source conveyed under this section must be accompanied
by the Installation Information.  But this requirement does not apply
if neither you nor any third party retains the ability to install
modified object code on the User Product (for example, the work has
been installed in ROM).

  The requirement to provide Installation Information does not include a
requirement to continue to provide support service, warranty, or updates
for a work that has been modified or installed by the recipient, or for
the User Product in which it has been modified or installed.  Access to a
network may be denied when the modification itself materially and
adversely affects the operation of the network or violates the rules and
protocols for communication across the network.

  Corresponding Source conveyed, and Installation Information provided,
in accord with this section must be in a format that is publicly
documented (and with an implementation available to the public in
source code form), and must require no special password or key for
unpacking, reading or copying.

  7. Additional Terms.

  ""Additional permissions"" are terms that supplement the terms of this
License by making exceptions from one or more of its conditions.
Additional permissions that are applicable to the entire Program shall
be treated as though they were included in this License, to the extent
that they are valid under applicable law.  If additional permissions
apply only to part of the Program, that part may be used separately
under those permissions, but the entire Program remains governed by
this License without regard to the additional permissions.

  When you convey a copy of a covered work, you may at your option
remove any additional permissions from that copy, or from any part of
it.  (Additional permissions may be written to require their own
removal in certain cases when you modify the work.)  You may place
additional permissions on material, added by you to a covered work,
for which you have or can give appropriate copyright permission.

  Notwithstanding any other provision of this License, for material you
add to a covered work, you may (if authorized by the copyright holders of
that material) supplement the terms of this License with terms:

    a) Disclaiming warranty or limiting liability differently from the
    terms of sections 15 and 16 of this License; or

    b) Requiring preservation of specified reasonable legal notices or
    author attributions in that material or in the Appropriate Legal
    Notices displayed by works containing it; or

    c) Prohibiting misrepresentation of the origin of that material, or
    requiring that modified versions of such material be marked in
    reasonable ways as different from the original version; or

    d) Limiting the use for publicity purposes of names of licensors or
    authors of the material; or

    e) Declining to grant rights under trademark law for use of some
    trade names, trademarks, or service marks; or

    f) Requiring indemnification of licensors and authors of that
    material by anyone who conveys the material (or modified versions of
    it) with contractual assumptions of liability to the recipient, for
    any liability that these contractual assumptions directly impose on
    those licensors and authors.

  All other non-permissive additional terms are considered ""further
restrictions"" within the meaning of section 10.  If the Program as you
received it, or any part of it, contains a notice stating that it is
governed by this License along with a term that is a further
restriction, you may remove that term.  If a license document contains
a further restriction but permits relicensing or conveying under this
License, you may add to a covered work material governed by the terms
of that license document, provided that the further restriction does
not survive such relicensing or conveying.

  If you add terms to a covered work in accord with this section, you
must place, in the relevant source files, a statement of the
additional terms that apply to those files, or a notice indicating
where to find the applicable terms.

  Additional terms, permissive or non-permissive, may be stated in the
form of a separately written license, or stated as exceptions;
the above requirements apply either way.

  8. Termination.

  You may not propagate or modify a covered work except as expressly
provided under this License.  Any attempt otherwise to propagate or
modify it is void, and will automatically terminate your rights under
this License (including any patent licenses granted under the third
paragraph of section 11).

  However, if you cease all violation of this License, then your
license from a particular copyright holder is reinstated (a)
provisionally, unless and until the copyright holder explicitly and
finally terminates your license, and (b) permanently, if the copyright
holder fails to notify you of the violation by some reasonable means
prior to 60 days after the cessation.

  Moreover, your license from a particular copyright holder is
reinstated permanently if the copyright holder notifies you of the
violation by some reasonable means, this is the first time you have
received notice of violation of this License (for any work) from that
copyright holder, and you cure the violation prior to 30 days after
your receipt of the notice.

  Termination of your rights under this section does not terminate the
licenses of parties who have received copies or rights from you under
this License.  If your rights have been terminated and not permanently
reinstated, you do not qualify to receive new licenses for the same
material under section 10.

  9. Acceptance Not Required for Having Copies.

  You are not required to accept this License in order to receive or
run a copy of the Program.  Ancillary propagation of a covered work
occurring solely as a consequence of using peer-to-peer transmission
to receive a copy likewise does not require acceptance.  However,
nothing other than this License grants you permission to propagate or
modify any covered work.  These actions infringe copyright if you do
not accept this License.  Therefore, by modifying or propagating a
covered work, you indicate your acceptance of this License to do so.

  10. Automatic Licensing of Downstream Recipients.

  Each time you convey a covered work, the recipient automatically
receives a license from the original licensors, to run, modify and
propagate that work, subject to this License.  You are not responsible
for enforcing compliance by third parties with this License.

  An ""entity transaction"" is a transaction transferring control of an
organization, or substantially all assets of one, or subdividing an
organization, or merging organizations.  If propagation of a covered
work results from an entity transaction, each party to that
transaction who receives a copy of the work also receives whatever
licenses to the work the party's predecessor in interest had or could
give under the previous paragraph, plus a right to possession of the
Corresponding Source of the work from the predecessor in interest, if
the predecessor has it or can get it with reasonable efforts.

  You may not impose any further restrictions on the exercise of the
rights granted or affirmed under this License.  For example, you may
not impose a license fee, royalty, or other charge for exercise of
rights granted under this License, and you may not initiate litigation
(including a cross-claim or counterclaim in a lawsuit) alleging that
any patent claim is infringed by making, using, selling, offering for
sale, or importing the Program or any portion of it.

  11. Patents.

  A ""contributor"" is a copyright holder who authorizes use under this
License of the Program or a work on which the Program is based.  The
work thus licensed is called the contributor's ""contributor version"".

  A contributor's ""essential patent claims"" are all patent claims
owned or controlled by the contributor, whether already acquired or
hereafter acquired, that would be infringed by some manner, permitted
by this License, of making, using, or selling its contributor version,
but do not include claims that would be infringed only as a
consequence of further modification of the contributor version.  For
purposes of this definition, ""control"" includes the right to grant
patent sublicenses in a manner consistent with the requirements of
this License.

  Each contributor grants you a non-exclusive, worldwide, royalty-free
patent license under the contributor's essential patent claims, to
make, use, sell, offer for sale, import and otherwise run, modify and
propagate the contents of its contributor version.

  In the following three paragraphs, a ""patent license"" is any express
agreement or commitment, however denominated, not to enforce a patent
(such as an express permission to practice a patent or covenant not to
sue for patent infringement).  To ""grant"" such a patent license to a
party means to make such an agreement or commitment not to enforce a
patent against the party.

  If you convey a covered work, knowingly relying on a patent license,
and the Corresponding Source of the work is not available for anyone
to copy, free of charge and under the terms of this License, through a
publicly available network server or other readily accessible means,
then you must either (1) cause the Corresponding Source to be so
available, or (2) arrange to deprive yourself of the benefit of the
patent license for this particular work, or (3) arrange, in a manner
consistent with the requirements of this License, to extend the patent
license to downstream recipients.  ""Knowingly relying"" means you have
actual knowledge that, but for the patent license, your conveying the
covered work in a country, or your recipient's use of the covered work
in a country, would infringe one or more identifiable patents in that
country that you have reason to believe are valid.

  If, pursuant to or in connection with a single transaction or
arrangement, you convey, or propagate by procuring conveyance of, a
covered work, and grant a patent license to some of the parties
receiving the covered work authorizing them to use, propagate, modify
or convey a specific copy of the covered work, then the patent license
you grant is automatically extended to all recipients of the covered
work and works based on it.

  A patent license is ""discriminatory"" if it does not include within
the scope of its coverage, prohibits the exercise of, or is
conditioned on the non-exercise of one or more of the rights that are
specifically granted under this License.  You may not convey a covered
work if you are a party to an arrangement with a third party that is
in the business of distributing software, under which you make payment
to the third party based on the extent of your activity of conveying
the work, and under which the third party grants, to any of the
parties who would receive the covered work from you, a discriminatory
patent license (a) in connection with copies of the covered work
conveyed by you (or copies made from those copies), or (b) primarily
for and in connection with specific products or compilations that
contain the covered work, unless you entered into that arrangement,
or that patent license was granted, prior to 28 March 2007.

  Nothing in this License shall be construed as excluding or limiting
any implied license or other defenses to infringement that may
otherwise be available to you under applicable patent law.

  12. No Surrender of Others' Freedom.

  If conditions are imposed on you (whether by court order, agreement or
otherwise) that contradict the conditions of this License, they do not
excuse you from the conditions of this License.  If you cannot convey a
covered work so as to satisfy simultaneously your obligations under this
License and any other pertinent obligations, then as a consequence you may
not convey it at all.  For example, if you agree to terms that obligate you
to collect a royalty for further conveying from those to whom you convey
the Program, the only way you could satisfy both those terms and this
License would be to refrain entirely from conveying the Program.

  13. Remote Network Interaction; Use with the GNU General Public License.

  Notwithstanding any other provision of this License, if you modify the
Program, your modified version must prominently offer all users
interacting with it remotely through a computer network (if your version
supports such interaction) an opportunity to receive the Corresponding
Source of your version by providing access to the Corresponding Source
from a network server at no charge, through some standard or customary
means of facilitating copying of software.  This Corresponding Source
shall include the Corresponding Source for any work covered by version 3
of the GNU General Public License that is incorporated pursuant to the
following paragraph.

  Notwithstanding any other provision of this License, you have
permission to link or combine any covered work with a work licensed
under version 3 of the GNU General Public License into a single
combined work, and to convey the resulting work.  The terms of this
License will continue to apply to the part which is the covered work,
but the work with which it is combined will remain governed by version
3 of the GNU General Public License.

  14. Revised Versions of this License.

  The Free Software Foundation may publish revised and/or new versions of
the GNU Affero General Public License from time to time.  Such new versions
will be similar in spirit to the present version, but may differ in detail to
address new problems or concerns.

  Each version is given a distinguishing version number.  If the
Program specifies that a certain numbered version of the GNU Affero General
Public License ""or any later version"" applies to it, you have the
option of following the terms and conditions either of that numbered
version or of any later version published by the Free Software
Foundation.  If the Program does not specify a version number of the
GNU Affero General Public License, you may choose any version ever published
by the Free Software Foundation.

  If the Program specifies that a proxy can decide which future
versions of the GNU Affero General Public License can be used, that proxy's
public statement of acceptance of a version permanently authorizes you
to choose that version for the Program.

  Later license versions may give you additional or different
permissions.  However, no additional obligations are imposed on any
author or copyright holder as a result of your choosing to follow a
later version.

  15. Disclaimer of Warranty.

  THERE IS NO WARRANTY FOR THE PROGRAM, TO THE EXTENT PERMITTED BY
APPLICABLE LAW.  EXCEPT WHEN OTHERWISE STATED IN WRITING THE COPYRIGHT
HOLDERS AND/OR OTHER PARTIES PROVIDE THE PROGRAM ""AS IS"" WITHOUT WARRANTY
OF ANY KIND, EITHER EXPRESSED OR IMPLIED, INCLUDING, BUT NOT LIMITED TO,
THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR
PURPOSE.  THE ENTIRE RISK AS TO THE QUALITY AND PERFORMANCE OF THE PROGRAM
IS WITH YOU.  SHOULD THE PROGRAM PROVE DEFECTIVE, YOU ASSUME THE COST OF
ALL NECESSARY SERVICING, REPAIR OR CORRECTION.

  16. Limitation of Liability.

  IN NO EVENT UNLESS REQUIRED BY APPLICABLE LAW OR AGREED TO IN WRITING
WILL ANY COPYRIGHT HOLDER, OR ANY OTHER PARTY WHO MODIFIES AND/OR CONVEYS
THE PROGRAM AS PERMITTED ABOVE, BE LIABLE TO YOU FOR DAMAGES, INCLUDING ANY
GENERAL, SPECIAL, INCIDENTAL OR CONSEQUENTIAL DAMAGES ARISING OUT OF THE
USE OR INABILITY TO USE THE PROGRAM (INCLUDING BUT NOT LIMITED TO LOSS OF
DATA OR DATA BEING RENDERED INACCURATE OR LOSSES SUSTAINED BY YOU OR THIRD
PARTIES OR A FAILURE OF THE PROGRAM TO OPERATE WITH ANY OTHER PROGRAMS),
EVEN IF SUCH HOLDER OR OTHER PARTY HAS BEEN ADVISED OF THE POSSIBILITY OF
SUCH DAMAGES.

  17. Interpretation of Sections 15 and 16.

  If the disclaimer of warranty and limitation of liability provided
above cannot be given local legal effect according to their terms,
reviewing courts shall apply local law that most closely approximates
an absolute waiver of all civil liability in connection with the
Program, unless a warranty or assumption of liability accompanies a
copy of the Program in return for a fee.

                     END OF TERMS AND CONDITIONS

            How to Apply These Terms to Your New Programs

  If you develop a new program, and you want it to be of the greatest
possible use to the public, the best way to achieve this is to make it
free software which everyone can redistribute and change under these terms.

  To do so, attach the following notices to the program.  It is safest
to attach them to the start of each source file to most effectively
state the exclusion of warranty; and each file should have at least
the ""copyright"" line and a pointer to where the full notice is found.

    <one line to give the program's name and a brief idea of what it does.>
    Copyright (C) <year>  <name of author>

    This program is free software: you can redistribute it and/or modify
    it under the terms of the GNU Affero General Public License as published
    by the Free Software Foundation, either version 3 of the License, or
    (at your option) any later version.

    This program is distributed in the hope that it will be useful,
    but WITHOUT ANY WARRANTY; without even the implied warranty of
    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
    GNU Affero General Public License for more details.

    You should have received a copy of the GNU Affero General Public License
    along with this program.  If not, see <https://www.gnu.org/licenses/>.

Also add information on how to contact you by electronic and paper mail.

  If your software can interact with users remotely through a computer
network, you should also make sure that it provides a way for users to
get its source.  For example, if your program is a web application, its
interface could display a ""Source"" link that leads users to an archive
of the code.  There are many ways you could offer source, and different
solutions will be better for different programs; see section 13 for the
specific requirements.

  You should also get your employer (if you work as a programmer) or school,
if any, to sign a ""copyright disclaimer"" for the program, if necessary.
For more information on this, and how to apply and follow the GNU AGPL, see
<https://www.gnu.org/licenses/>.
";
}
// Detector adaptado de RyTuneX/Helpers/SystemStateDetector.cs de Rayen Ghanmi e colaboradores.
// 16/12/2026: somente leitura, sem sincronização nem log. Estados parciais ficam como desconhecidos.
// SPDX-License-Identifier: AGPL-3.0-only
internal static class SystemStateDetector
{

 [ThreadStatic] static List<string> evidence;
 static void Observe(RegistryHive hive,string path,string name,object goal){
  if(evidence==null||evidence.Count>=8)return;
  string actual="sem valor explícito";
  try{
   using(var root=RegistryKey.OpenBaseKey(hive,RegView))
   using(var key=root.OpenSubKey(path)){
    var value=key?.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
    if(value is int||value is string){string s=value.ToString();actual=s.Length<=50&&s.All(c=>!char.IsControl(c))?s:"formato diferente";}
   }
  }catch{actual="sem acesso";}
  evidence.Add((hive==RegistryHive.CurrentUser?"HKCU":"HKLM")+"\\"+path+"\n"+name+"   ·   Atual   "+actual+"   ·   Referência   "+goal);
 }
 public static string Detail(string id){
  evidence=new List<string>();
  try{bool? value=DetectState(id);
   return id+"   ·   "+(value==true?"Corresponde":value==false?"Diferente":"Sem confirmação")+"\n\n"+(evidence.Count>0?string.Join("\n\n",evidence):"Esta função não tem uma comparação direta de valores disponível.")+"\n\nUm valor diferente não significa falha. Até oito comparações exibidas.";
  }finally{evidence=null;}
 }

    private static readonly RegistryView RegView =
        Environment.Is64BitOperatingSystem && !Environment.Is64BitProcess
            ? RegistryView.Registry64
            : RegistryView.Default;

    // Returns true if the optimization is active, false if not, null if unknown.
    public static bool? DetectState(string tag)
    {
        return tag switch
        {
            // Optimize System Page

            "RecommendedSectionStartMenu" => All(
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\Explorer", "HideRecommendedSection", 1),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Microsoft\PolicyManager\current\device\Start", "HideRecommendedSection", 1),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Microsoft\PolicyManager\current\device\Education", "IsEducationEnvironment", 1)),

            "LegacyBootMenu" => null, // fall back to stored state

            "OptimizeNTFS" => DwordEquals(RegistryHive.LocalMachine,
                @"SYSTEM\CurrentControlSet\Control\FileSystem", "NtfsMftZoneReservation", 2),

            "PrioritizeForegroundApplications" => DwordEquals(RegistryHive.LocalMachine,
                @"SYSTEM\CurrentControlSet\Control\PriorityControl", "Win32PrioritySeparation", 42),

            "WPBT" => DwordEquals(RegistryHive.LocalMachine,
                @"SYSTEM\CurrentControlSet\Control\Session Manager", "DisableWpbtExecution", 1),

            "ServiceHostSplitting" => DwordEquals(RegistryHive.LocalMachine,
                @"SYSTEM\CurrentControlSet\Control",
                "SvcHostSplitThresholdInKB",
                (int)Math.Min(
                    (ulong)Math.Ceiling(
                        Math.Max(0,SystemData.Ram()[1])
                    ) * 1024UL * 1024UL,
                    int.MaxValue)),

            "MenuShowDelay" => StringEquals(RegistryHive.CurrentUser,
                @"Control Panel\Desktop", "MenuShowDelay", "0"),

            "MouseHoverTime" => StringEquals(RegistryHive.CurrentUser,
                @"Control Panel\Mouse", "MouseHoverTime", "0"),

            "KeyboardLatency" => All(
                StringEquals(RegistryHive.CurrentUser,
                    @"Control Panel\Keyboard", "KeyboardDelay", "0"),
                StringEquals(RegistryHive.CurrentUser,
                    @"Control Panel\Keyboard", "KeyboardSpeed", "31")),

            "MouseAcceleration" => All(
                StringEquals(RegistryHive.CurrentUser,
                    @"Control Panel\Mouse", "MouseSpeed", "0"),
                StringEquals(RegistryHive.CurrentUser,
                    @"Control Panel\Mouse", "MouseThreshold1", "0"),
                StringEquals(RegistryHive.CurrentUser,
                    @"Control Panel\Mouse", "MouseThreshold2", "0")),

            "BackgroundApps" => All(
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", 1),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsRunInBackground", 0),
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\Search", "BackgroundAppGlobalToggle", 0)),

            "AutoComplete" => Not(StringEquals(RegistryHive.CurrentUser,
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\AutoComplete", "AutoSuggest", "yes")),

            "CrashDump" => DwordEquals(RegistryHive.LocalMachine,
                @"SYSTEM\CurrentControlSet\Control\CrashControl", "CrashDumpEnabled", 3),

            "RemoteAssistance" => DwordEquals(RegistryHive.LocalMachine,
                @"System\CurrentControlSet\Control\Remote Assistance", "fAllowToGetHelp", 0),

            "WindowShake" => DwordEquals(RegistryHive.CurrentUser,
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "DisallowShaking", 1),

            "CopyMoveContextMenu" => All(
                ValueExists(RegistryHive.LocalMachine,
                    @"SOFTWARE\Classes\AllFilesystemObjects\shellex\ContextMenuHandlers\Copy To"),
                ValueExists(RegistryHive.LocalMachine,
                    @"SOFTWARE\Classes\AllFilesystemObjects\shellex\ContextMenuHandlers\Move To")),

            "TaskTimeouts" => All(
                StringEquals(RegistryHive.CurrentUser,
                    @"Control Panel\Desktop", "AutoEndTasks", "1"),
                StringEquals(RegistryHive.CurrentUser,
                    @"Control Panel\Desktop", "HungAppTimeout", "1000"),
                StringEquals(RegistryHive.CurrentUser,
                    @"Control Panel\Desktop", "WaitToKillAppTimeout", "2000"),
                StringEquals(RegistryHive.CurrentUser,
                    @"Control Panel\Desktop", "LowLevelHooksTimeout", "1000")),

            "LowDiskSpaceChecks" => DwordEquals(RegistryHive.CurrentUser,
                @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", "NoLowDiskSpaceChecks", 1),

            "LinkResolve" => All(
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", "LinkResolveIgnoreLinkInfo", 1),
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", "NoResolveSearch", 1),
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", "NoResolveTrack", 1),
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", "NoInternetOpenWith", 1)),

            "ServiceTimeouts" => StringEquals(RegistryHive.LocalMachine,
                @"SYSTEM\CurrentControlSet\Control", "WaitToKillServiceTimeout", "2000"),

            "RemoteRegistry" => ServiceDisabled("RemoteRegistry"),

            "FileExtensionsAndHiddenFiles" => All(
                DwordEquals(RegistryHive.CurrentUser,
                    @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideFileExt", 0),
                DwordEquals(RegistryHive.CurrentUser,
                    @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Hidden", 1)),

            "SystemProfile" => All(
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "SystemResponsiveness", 10),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "NoLazyMode", 1),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "AlwaysOn", 1),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games", "GPU Priority", 8)),

            "TelemetryServices" => All(
                ServiceDisabled("DiagTrack"),
                ServiceDisabled("dmwappushservice"),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 0),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\DataCollection", "AllowTelemetry", 0)),

            "HomeGroup" => All(
                ServiceDisabled("HomeGroupListener"),
                ServiceDisabled("HomeGroupProvider")),

            "PrintService" => ServiceDisabled("Spooler"),

            "SysMain" => All(
                ServiceDisabled("SysMain"),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\PrefetchParameters", "EnableSuperfetch", 0),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\PrefetchParameters", "EnablePrefetcher", 0)),

            "CompatibilityAssistant" => All(
                ServiceDisabled("PcaSvc"),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\AppCompat", "DisableUAR", 1),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\AppCompat", "AITEnable", 0)),

            "SystemRestore" => All(
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows NT\SystemRestore", "DisableSR", 1),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows NT\SystemRestore", "DisableConfig", 1)),

            "WindowsTransparency" => DwordEquals(RegistryHive.CurrentUser,
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 0),

            "WindowsDarkMode" => All(
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 0),
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0)),

            "VerboseLogon" => DwordEquals(RegistryHive.LocalMachine,
                @"Software\Microsoft\Windows\CurrentVersion\Policies\System", "VerboseStatus", 1),

            "ClassicContextMenu" => KeyExists(RegistryHive.CurrentUser,
                @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32"),

            "Search" => ServiceDisabled("WSearch"),

            "Biometrics" => DwordEquals(RegistryHive.LocalMachine,
                @"SOFTWARE\Policies\Microsoft\Biometrics", "Enabled", 0),

            "SMBv1" => DwordEquals(RegistryHive.LocalMachine,
                @"SYSTEM\CurrentControlSet\Services\LanmanServer\Parameters", "SMB1", 0),

            "SMBv2" => DwordEquals(RegistryHive.LocalMachine,
                @"SYSTEM\CurrentControlSet\Services\LanmanServer\Parameters", "SMB2", 0),

            "ErrorReporting" => All(
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Microsoft\Windows\Windows Error Reporting", "Disabled", 1),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Microsoft\Windows\Windows Error Reporting", "AutoApproveOSDumps", 0),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Microsoft\Windows\Windows Error Reporting", "DontShowUI", 1),
                ServiceDisabled("WerSvc")),

            "Cortana" => All(
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\Windows Search", "AllowCortana", 0),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\Windows Search", "DisableWebSearch", 1),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\Windows Search", "ConnectedSearchUseWeb", 0),
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\Search", "BingSearchEnabled", 0)),

            "GamingMode" => All(
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1),
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\GameBar", "AllowAutoGameMode", 1),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", 2)),

            "FullscreenOptimizations" => All(
                DwordEquals(RegistryHive.CurrentUser,
                    @"System\GameConfigStore", "GameDVR_DXGIHonorFSEWindowsCompatible", 0),
                DwordEquals(RegistryHive.CurrentUser,
                    @"System\GameConfigStore", "GameDVR_FSEBehavior", 0),
                DwordEquals(RegistryHive.CurrentUser,
                    @"System\GameConfigStore", "GameDVR_FSEBehaviorMode", 0),
                DwordEquals(RegistryHive.CurrentUser,
                    @"System\GameConfigStore", "GameDVR_HonorUserFSEBehaviorMode", 0)),

            "UsbPowerSaving" => null,

            "PowerThrottling" => All(
                DwordEquals(RegistryHive.LocalMachine,
                    @"SYSTEM\CurrentControlSet\Control\Power\PowerThrottling", "PowerThrottlingOff", 1),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SYSTEM\CurrentControlSet\Control\USB\AutomaticSurpriseRemoval", "AttemptRecoveryFromUsbPowerDrain", 0)),

            "GpuDriverTweaks" => AnyDisplayAdapterTweaksApplied(),

            "StoreUpdates" => All(
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SilentInstalledAppsEnabled", 0),
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "PreInstalledAppsEnabled", 0),
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "OemPreInstalledAppsEnabled", 0),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableWindowsConsumerFeatures", 1)),

            "OneDrive" => DwordEquals(RegistryHive.LocalMachine,
                @"SOFTWARE\Policies\Microsoft\Windows\OneDrive", "DisableFileSyncNGSC", 1),

            "NewsAndInterests" => All(
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", 0),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\Windows Feeds", "EnableFeeds", 0)),

            "Hibernation" => DwordEquals(RegistryHive.LocalMachine,
                @"System\CurrentControlSet\Control\Power", "PlatformAoAcOverride", 0),

            "EndTask" => DwordEquals(RegistryHive.CurrentUser,
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\TaskbarDeveloperSettings", "TaskbarEndTask", 1),

            "MediaPlayerSharing" => ServiceDisabled("WMPNetworkSvc"),

            // Privacy Page

            "SpotlightFeatures" => All(
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "DisableWindowsSpotlightFeatures", 1),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "ConfigureWindowsSpotlight", 2),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableThirdPartySuggestions", 1)),

            "TailoredExperiences" => All(
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableTailoredExperiencesWithDiagnosticData", 1)),

            "CloudOptimizedContent" => DwordEquals(RegistryHive.LocalMachine,
                @"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableCloudOptimizedContent", 1),

            "FeedbackNotifications" => DwordEquals(RegistryHive.LocalMachine,
                @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "DoNotShowFeedbackNotifications", 1),

            "AdvertisingID" => All(
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 0),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\AdvertisingInfo", "DisabledByGroupPolicy", 1)),

            "BluetoothAdvertising" => DwordEquals(RegistryHive.LocalMachine,
                @"SOFTWARE\Microsoft\PolicyManager\current\device\Bluetooth", "AllowAdvertising", 0),

            "AutomaticRestartSignOn" => DwordEquals(RegistryHive.LocalMachine,
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "DisableAutomaticRestartSignOn", 1),

            "HandwritingDataSharing" => DwordEquals(RegistryHive.LocalMachine,
                @"SOFTWARE\Policies\Microsoft\Windows\TabletPc", "PreventHandwritingDataSharing", 1),

            "TextInputDataCollection" => DwordEquals(RegistryHive.LocalMachine,
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\TextInput", "AllowLinguisticDataCollection", 0),

            "InputPersonalization" => DwordEquals(RegistryHive.LocalMachine,
                @"SOFTWARE\Policies\Microsoft\InputPersonalization", "AllowInputPersonalization", 0),

            "SafeSearchMode" => DwordEquals(RegistryHive.CurrentUser,
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\SearchSettings", "SafeSearchMode", 0),

            "ActivityUploads" => DwordEquals(RegistryHive.LocalMachine,
                @"SOFTWARE\Policies\Microsoft\Windows\System", "UploadUserActivities", 0),

            "ClipboardSync" => DwordEquals(RegistryHive.LocalMachine,
                @"SOFTWARE\Policies\Microsoft\Windows\System", "AllowCrossDeviceClipboard", 0),

            "MessageSync" => DwordEquals(RegistryHive.LocalMachine,
                @"Software\Policies\Microsoft\Windows\Messaging", "AllowMessageSync", 0),

            "SettingSync" => All(
                DwordEquals(RegistryHive.LocalMachine,
                    @"Software\Policies\Microsoft\Windows\SettingSync", "DisableCredentialsSettingSync", 2),
                DwordEquals(RegistryHive.LocalMachine,
                    @"Software\Policies\Microsoft\Windows\SettingSync", "DisableCredentialsSettingSyncUserOverride", 1),
                DwordEquals(RegistryHive.LocalMachine,
                    @"Software\Policies\Microsoft\Windows\SettingSync", "DisableApplicationSettingSync", 2)),

            "VoiceActivation" => DwordEquals(RegistryHive.LocalMachine,
                @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsActivateWithVoice", 2),

            "FindMyDevice" => All(
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\FindMyDevice", "AllowFindMyDevice", 0),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\FindMyDevice", "LocationSyncEnabled", 0)),

            "ActivityFeed" => DwordEquals(RegistryHive.LocalMachine,
                @"SOFTWARE\Policies\Microsoft\Windows\System", "EnableActivityFeed", 0),

            "Cdp" => DwordEquals(RegistryHive.LocalMachine,
                @"SOFTWARE\Policies\Microsoft\Windows\System", "EnableCdp", 0),

            "DiagnosticsToast" => DwordEquals(RegistryHive.CurrentUser,
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Diagnostics\DiagTrack", "ShowedToastAtLevel", 1),

            "OnlineSpeechPrivacy" => DwordEquals(RegistryHive.CurrentUser,
                @"Software\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy", "HasAccepted", 0),

            "LocationAccess" or "LocationFeatures" => All(
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\LocationAndSensors", "DisableLocation", 1),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\LocationAndSensors", "DisableWindowsLocationProvider", 1)),

            // Features Page

            "GameBar" => All(
                DwordEquals(RegistryHive.CurrentUser,
                    @"System\GameConfigStore", "GameDVR_Enabled", 0),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR", 0),
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0),
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\GameBar", "UseNexusForGameBarEnabled", 0)),

            "QuickAccessHistory" => All(
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\Explorer", "ShowRecent", 0),
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\Explorer", "ShowFrequent", 0),
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowTaskViewButton", 0),
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "LaunchTo", 1)),

            "StartMenuAds" => All(
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SystemPaneSuggestionsEnabled", 0),
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "ContentDeliveryAllowed", 0),
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338389Enabled", 0)),

            "MyPeople" => DwordEquals(RegistryHive.CurrentUser,
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Advanced\People", "PeopleBand", 0),

            "Drivers" => All(
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "ExcludeWUDriversInQualityUpdate", 1),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\Device Metadata", "PreventDeviceMetadataFromNetwork", 1),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Microsoft\Windows\CurrentVersion\DriverSearching", "SearchOrderConfig", 0)),

            "WindowsInk" => All(
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\WindowsInkWorkspace", "AllowWindowsInkWorkspace", 0),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\WindowsInkWorkspace", "AllowSuggestedAppsInWindowsInkWorkspace", 0)),

            "SpellingAndTypingFeatures" => All(
                DwordEquals(RegistryHive.CurrentUser,
                    @"SOFTWARE\Microsoft\TabletTip\1.7", "EnableAutocorrection", 0),
                DwordEquals(RegistryHive.CurrentUser,
                    @"SOFTWARE\Microsoft\TabletTip\1.7", "EnableSpellchecking", 0),
                DwordEquals(RegistryHive.CurrentUser,
                    @"SOFTWARE\Microsoft\TabletTip\1.7", "EnableTextPrediction", 0)),

            "FaxService" => ServiceDisabled("Fax"),

            "InsiderService" => All(
                ServiceDisabled("wisvc"),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\PreviewBuilds", "AllowBuildPreview", 0),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\PreviewBuilds", "EnableConfigFlighting", 0),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\PreviewBuilds", "EnableExperimentation", 0)),

            "SmartScreen" => All(
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\System", "EnableSmartScreen", 0),
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Edge", "SmartScreenEnabled", 0),
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\Policies\Attachments", "SaveZoneInformation", 1)),

            "CloudClipboard" => All(
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\System", "AllowClipboardHistory", 0),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\System", "AllowCrossDeviceClipboard", 0),
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Clipboard", "EnableClipboardHistory", 0)),

            "StickyKeys" => All(
                StringEquals(RegistryHive.CurrentUser,
                    @"Control Panel\Accessibility\StickyKeys", "Flags", "506"),
                StringEquals(RegistryHive.CurrentUser,
                    @"Control Panel\Accessibility\Keyboard Response", "Flags", "122"),
                StringEquals(RegistryHive.CurrentUser,
                    @"Control Panel\Accessibility\ToggleKeys", "Flags", "58")),

            "CastToDevice" => ValueExists(RegistryHive.LocalMachine,
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked",
                "{7AD84985-87B4-4a16-BE58-8B72A5B390F7}"),

            "VBS" => All(
                DwordEquals(RegistryHive.LocalMachine,
                    @"SYSTEM\CurrentControlSet\Control\DeviceGuard", "EnableVirtualizationBasedSecurity", 0),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled", 0),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\CredentialGuard", "Enabled", 0)),

            "TaskbarToLeft" => DwordEquals(RegistryHive.CurrentUser,
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAl", 0),

            "SnapAssist" => All(
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "EnableSnapAssistFlyout", 0),
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "EnableSnapBar", 0),
                StringEquals(RegistryHive.CurrentUser,
                    @"Control Panel\Desktop", "DockMoving", "0")),

            "Widgets" => All(
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarDa", 0),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\Windows Feeds", "EnableFeeds", 0),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", 0)),

            "Chat" => DwordEquals(RegistryHive.CurrentUser,
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarMn", 0),

            "FilesCompactMode" => DwordEquals(RegistryHive.CurrentUser,
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "UseCompactMode", 1),

            "Stickers" => Not(DwordEquals(RegistryHive.LocalMachine,
                @"SOFTWARE\Microsoft\PolicyManager\current\device\Stickers", "EnableStickers", 1)),

            "EdgeDiscoverBar" => All(
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Edge", "HubsSidebarEnabled", 0),
                DwordEquals(RegistryHive.CurrentUser,
                    @"SOFTWARE\Policies\Microsoft\Edge", "HubsSidebarEnabled", 0),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Edge", "WebWidgetAllowed", 0)),

            "EdgeTelemetry" => All(
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Edge", "MetricsReportingEnabled", 0),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Edge", "PersonalizationReportingEnabled", 0),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Edge", "UserFeedbackAllowed", 0),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Edge", "StartupBoostEnabled", 0),
                ServiceDisabled("edgeupdate")),

            "CoPilotAI" => All(
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1),
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1),
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowCopilotButton", 0)),

            "WindowsRecall" => All(
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis", 1),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "AllowRecallEnablement", 0),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "TurnOffSavingSnapshots", 1)),

            "VisualStudioTelemetry" => All(
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\VisualStudio\Telemetry", "TurnOffSwitch", 1),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\VisualStudio\Feedback", "DisableFeedbackDialog", 1),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\VisualStudio\SQM", "OptIn", 0),
                ServiceDisabled("VSStandardCollectorService150")),

            "NvidiaTelemetry" => ServiceDisabled("NvTelemetryContainer"),

            "ChromeTelemetry" => All(
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Google\Chrome", "MetricsReportingEnabled", 0),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Google\Chrome", "ChromeCleanupReportingEnabled", 0),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Google\Chrome", "ChromeCleanupEnabled", 0),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Google\Chrome", "UserFeedbackAllowed", 0),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Google\Chrome", "DeviceMetricsReportingEnabled", 0)),

            "FirefoxTelemetry" => All(
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Mozilla\Firefox", "DisableTelemetry", 1),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Mozilla\Firefox", "DisableDefaultBrowserAgent", 1)),

            "WindowsAI" => All(
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAgentConnectors", 1),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis", 1),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "AllowRecallEnablement", 0)),

            // Timer Resolution
            "GlobalTimerResolution" => DwordEquals(RegistryHive.LocalMachine,
                @"SYSTEM\CurrentControlSet\Control\Session Manager\kernel", "GlobalTimerResolutionRequests", 1),

            "HPET" => null, // bcdedit state, fall back to stored

            "DynamicTick" => null, // bcdedit state, fall back to stored

            // Memory Optimization
            "Prefetch" => DwordEquals(RegistryHive.LocalMachine,
                @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\PrefetchParameters", "EnablePrefetcher", 0),

            "LargeSystemCache" => DwordEquals(RegistryHive.LocalMachine,
                @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management", "LargeSystemCache", 1),

            "NDU" => ServiceDisabled("Ndu"),

            "PageFileEncryption" => null, // fsutil state, fall back to stored

            // Notification Controls
            "LockScreenNotifications" => DwordEquals(RegistryHive.CurrentUser,
                @"Software\Policies\Microsoft\Windows\CurrentVersion\PushNotifications", "NoToastApplicationNotificationOnLockScreen", 1),

            "ToastNotifications" => DwordEquals(RegistryHive.CurrentUser,
                @"Software\Policies\Microsoft\Windows\CurrentVersion\PushNotifications", "NoToastApplicationNotification", 1),

            "NotificationCenter" => DwordEquals(RegistryHive.CurrentUser,
                @"Software\Policies\Microsoft\Windows\Explorer", "DisableNotificationCenter", 1),

            "SuggestedActions" => DwordEquals(RegistryHive.CurrentUser,
                @"Software\Microsoft\Windows\CurrentVersion\SmartActionPlatform\SmartClipboard", "Disabled", 1),

            // Privacy Hardening
            "WiFiSense" => DwordEquals(RegistryHive.LocalMachine,
                @"SOFTWARE\Microsoft\WcmSvc\wifinetworkmanager\config", "AutoConnectAllowedOEM", 0),

            "WebSearchResults" => All(
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", 1),
                DwordEquals(RegistryHive.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\Search", "BingSearchEnabled", 0)),

            "AppLaunchTracking" => DwordEquals(RegistryHive.CurrentUser,
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_TrackProgs", 0),

            "TimelineHistory" => All(
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\System", "EnableActivityFeed", 0),
                DwordEquals(RegistryHive.LocalMachine,
                    @"SOFTWARE\Policies\Microsoft\Windows\System", "PublishUserActivities", 0)),

            // Context Menu
            "TakeOwnership" => null, // shell handler, fall back to stored

            "OpenCmdHere" => null, // shell handler, fall back to stored

            "CopyFilePath" => null, // shell handler, fall back to stored

            _ => null
        };
    }

    private static bool? DwordEquals(RegistryHive hive, string keyPath, string valueName, int expected)
    {
        Observe(hive,keyPath,valueName,expected);
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, RegView);
            using var key = baseKey.OpenSubKey(keyPath, writable: false);
            if (key == null) return null;

            var val = key.GetValue(valueName);
            if (val is int intVal) return intVal == expected;
            return null;
        }
        catch
        {
            return null;
        }
    }

    private static bool? StringEquals(RegistryHive hive, string keyPath, string valueName, string expected)
    {
        Observe(hive,keyPath,valueName,expected);
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, RegView);
            using var key = baseKey.OpenSubKey(keyPath, writable: false);
            if (key == null) return null;

            var val = key.GetValue(valueName);
            if (val is string strVal) return strVal.Equals(expected, StringComparison.OrdinalIgnoreCase);
            return null;
        }
        catch
        {
            return null;
        }
    }

    private static bool? KeyExists(RegistryHive hive, string keyPath)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, RegView);
            using var key = baseKey.OpenSubKey(keyPath, writable: false);
            return key != null;
        }
        catch
        {
            return null;
        }
    }

    private static bool? ValueExists(RegistryHive hive, string keyPath, string valueName = null)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, RegView);
            using var key = baseKey.OpenSubKey(keyPath, writable: false);
            if (key == null) return false;
            if (valueName == null) return true;
            return key.GetValue(valueName) != null;
        }
        catch
        {
            return null;
        }
    }

    private static bool? AnyDisplayAdapterTweaksApplied()
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegView);
            using var classKey = baseKey.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}",
                writable: false);

            if (classKey == null) return null;

            var sawAdapterKey = false;
            foreach (var subKeyName in classKey.GetSubKeyNames())
            {
                if (subKeyName.Length != 4 || !subKeyName.All(char.IsDigit))
                {
                    continue;
                }

                sawAdapterKey = true;
                using var adapterKey = classKey.OpenSubKey(subKeyName, writable: false);
                if (adapterKey == null) continue;

                var amdTweaksApplied =
                    DwordValueEquals(adapterKey, "EnableULPS", 0) &&
                    DwordValueEquals(adapterKey, "DisablePowerGating", 1);
                var nvidiaTweaksApplied =
                    DwordValueEquals(adapterKey, "DisableDynamicPstate", 1) &&
                    DwordValueEquals(adapterKey, "DisableASyncPstates", 1);
                var intelTweaksApplied =
                    DwordValueEquals(adapterKey, "Display1_DisableAsyncFlips", 1) &&
                    DwordValueEquals(adapterKey, "AdaptiveVsyncEnable", 0);

                if (amdTweaksApplied || nvidiaTweaksApplied || intelTweaksApplied)
                {
                    return true;
                }
            }

            return sawAdapterKey ? false : null;
        }
        catch
        {
            return null;
        }
    }

    private static bool DwordValueEquals(RegistryKey key, string valueName, int expected)
    {
        return key.GetValue(valueName) is int value && value == expected;
    }

    private static bool? ServiceDisabled(string serviceName)
    {
        return DwordEquals(RegistryHive.LocalMachine,
            $@"SYSTEM\CurrentControlSet\Services\{serviceName}", "Start", 4);
    }

    private static bool? Not(bool? value) => value.HasValue ? !value.Value : null;

    // Do not count partial evidence as a confirmed match.
    private static bool? All(params bool?[] checks)
    {
        var seenTrue = false; bool unknown=false;
        foreach (var c in checks)
        {
            if (c == false) return false;
            if (c == true) seenTrue = true;else unknown=true;
        }
        return seenTrue && !unknown ? true : null;
    }
}


// 2.4 • Ajustes trazidos do RyTuneX 1.8.1 (Rayen Ghanmi e colaboradores, AGPL-3.0), com gravação nativa, cópia e conferência por valor.
static class Ry {
 public sealed class Op{public char K;public string[] A;}
 public sealed class Item{
  public string Tag,Title,Note,Group="";public int Page,Level;public bool Picked,Shell,Reboot;
  // Recomendado só quando combina com o PC de quem está usando.
  public bool Rec=>Picked&&Why==null;public string Why=>Pc.Now?.Why(Tag);
  // Ajustes sem ganho comprovado saem da lista. Quem já ligou ainda consegue desfazer.
  public bool Retired=>Old.Contains(Tag);
  public readonly List<Op> On=new List<Op>(),Off=new List<Op>();
  public bool Update=>Tag.StartsWith("WU_",StringComparison.Ordinal);
 }
 static readonly HashSet<string> Old=new HashSet<string>{"HPET","DynamicTick","Congestion","LargeSystemCache"};
 public struct State{
  public int Total,Good,Locked;public bool Saved,Absent;public bool? Hint;public string Missing;
  public bool Full=>Absent?false:Total>0?Good==Total:Hint??Saved;
  public bool Part=>Total>0&&Good>0&&Good<Total;
  public string Text=>Absent?"Não existe neste PC":Total==0?(Full?(Saved?"Aplicado pelo Vértice":"Já configurado"):"Não aplicado"):Full?"Aplicado e conferido":Part?"Parcial   ·   "+Good+" de "+Total:"Não aplicado";
 }
 public sealed class Result{public string Tag;public int Good,Failed,Skipped;public string Message="";}
 internal sealed class Spot{public RegistryKey Root;public string RootId,Path,Name;}
 public static readonly Item[] All=Parse(RyData.Catalog);
 public static Item Find(string tag)=>All.FirstOrDefault(x=>x.Tag==tag);
 public const string Base=@"SOFTWARE\Vertice",Store=Base+@"\Ajustes24";
 public static string Sid=>System.Security.Principal.WindowsIdentity.GetCurrent().User.Value;
 public static bool IsAdmin{get{try{using(var me=System.Security.Principal.WindowsIdentity.GetCurrent())return new System.Security.Principal.WindowsPrincipal(me).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);}catch{return false;}}}

 static Item[] Parse(string text){
  var list=new List<Item>();
  foreach(var raw in text.Split('\n')){
   var line=raw.TrimEnd('\r');if(line.Length<2)continue;
   var a=line.Substring(1).Split('¦');
   if(line[0]=='#')list.Add(new Item{Tag=a[0],Page=int.Parse(a[1],CultureInfo.InvariantCulture),Level=int.Parse(a[2],CultureInfo.InvariantCulture),Picked=a[3]=="1",Shell=a[4].Contains("E"),Reboot=a[4].Contains("R"),Title=a[5],Note=a[6],Group=a[7]});
   else (line[0]=='+'?list[list.Count-1].On:list[list.Count-1].Off).Add(new Op{K=a[0][0],A=a.Skip(1).ToArray()});
  }
  return list.ToArray();
 }

 static Spot Place(string hive,string path,string name,string sid){
  switch(hive){
   case "M":return new Spot{Root=Registry.LocalMachine,RootId="M",Path=path,Name=name};
   case "C":return new Spot{Root=Registry.LocalMachine,RootId="M",Path=@"SOFTWARE\Classes\"+path,Name=name};
   case "U":return new Spot{Root=Registry.Users,RootId="A",Path=sid+@"\"+path,Name=name};
   case "A":return new Spot{Root=Registry.Users,RootId="A",Path=path,Name=name};
   default:throw new InvalidDataException();
  }
 }
 static readonly Dictionary<string,string[]> Vendors=new Dictionary<string,string[]>{{"AMD",new[]{"AMD","Advanced Micro","Radeon"}},{"NVIDIA",new[]{"NVIDIA"}},{"INTEL",new[]{"Intel"}}};
 // Um caminho terminado em \[*] ou \[FABRICANTE] vale para cada subchave encontrada no PC.
 static IEnumerable<Spot> Spots(Op op,string sid){
  string hive=op.A[0],path=op.A[1],name=op.K=='X'?"":op.A[2];
  int cut=path.LastIndexOf(@"\[",StringComparison.Ordinal);
  if(cut<0||!path.EndsWith("]",StringComparison.Ordinal)){yield return Place(hive,path,name,sid);yield break;}
  string filter=path.Substring(cut+2).TrimEnd(']'),parent=path.Substring(0,cut);
  string[] names;
  using(var k=Place(hive,parent,name,sid).Root.OpenSubKey(parent))names=k==null?new string[0]:k.GetSubKeyNames();
  foreach(var n in names){
   if(filter!="*"){
    if(!VendorHere(filter))yield break;
    if(!System.Text.RegularExpressions.Regex.IsMatch(n,@"^\d{4}$"))continue;
    string about="";
    try{using(var k=Registry.LocalMachine.OpenSubKey(parent+@"\"+n))about=k?.GetValue("DriverDesc")+" "+k?.GetValue("ProviderName");}catch{continue;}
    if(!Vendors[filter].Any(v=>about.IndexOf(v,StringComparison.OrdinalIgnoreCase)>=0))continue;
   }
   yield return Place(hive,parent+@"\"+n,name,sid);
  }
 }
 public static Func<string,bool> VendorHere=SystemData.Maker;
 public static Func<double> RamGb=()=>SystemData.Ram()[1];
 static object Value(Op op){
  string d=op.A[4];
  if(op.A[3]=="SZ")return d;
  if(op.A[3]!="DWORD")throw new InvalidDataException();
  if(d=="@RAM"){double gb=Math.Ceiling(RamGb());if(gb<1)throw new InvalidDataException();d=Math.Min(uint.MaxValue,gb*1048576).ToString(CultureInfo.InvariantCulture);}
  return unchecked((int)uint.Parse(d,CultureInfo.InvariantCulture));
 }
 static object ReadValue(Spot s){using(var k=s.Root.OpenSubKey(s.Path))return k?.GetValue(s.Name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);}
 static bool Same(object a,object b)=>a is int x&&b is int y?x==y:a is string p&&b is string q&&p==q;
 const string Services=@"SYSTEM\CurrentControlSet\Services\";
 public static bool Touches(string path,string name)=>All.Any(x=>x.On.Count<=4&&x.On.Any(o=>o.K=='S'&&Spots(o,"S-1-5-0").Any(s=>s.RootId=="A"&&name.Equals(s.Name,StringComparison.OrdinalIgnoreCase)&&s.Path.EndsWith(@"\"+path,StringComparison.OrdinalIgnoreCase))));
 public static int ServiceMode(string id){
  try{using(var k=Registry.LocalMachine.OpenSubKey(Services+id)){if(k==null||!(k.GetValue("Start") is int m))return -1;return m==2&&Equals(k.GetValue("DelayedAutoStart"),1)?12:m;}}catch{return -2;}
 }

 internal static Func<Spot,object> Look=ReadValue;
 // Só afirma que a tarefa não existe quando o Windows deixou olhar.
 static bool NoTask(string path){try{using(var k=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Schedule\TaskCache\Tree"+path))if(k!=null)return false;using(var root=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Schedule\TaskCache\Tree"))return root!=null;}catch{return false;}}
 static void Weigh(ref State s,Spot p,Func<object,bool> right){
  object v;try{v=Look(p);}catch(Exception e)when(e is System.Security.SecurityException||e is UnauthorizedAccessException){s.Locked++;return;}
  s.Total++;if(right(v))s.Good++;else s.Missing+=(s.Missing==null?"":"; ")+p.Path+" > "+p.Name;
 }
 public static State Read(Item item,string sid){
  var s=new State();
  foreach(var op in item.On)try{
   switch(op.K){
    case 'S':var want=Value(op);foreach(var p in Spots(op,sid))Weigh(ref s,p,v=>Same(v,want));break;
    case 'D':foreach(var p in Spots(op,sid))Weigh(ref s,p,v=>v==null);break;
    case 'V':int mode=ServiceMode(op.A[0]);if(mode<0)break;s.Total++;if((mode==12?2:mode).ToString()==op.A[1])s.Good++;else s.Missing+=(s.Missing==null?"":"; ")+"serviço "+op.A[0];break;
   }
  }catch{}
  s.Saved=HasBackup(item.Tag);
  s.Absent=s.Total==0&&s.Locked==0&&item.On.All(o=>"SDVX".IndexOf(o.K)>=0||o.K=='T'&&NoTask(o.A[0]));
  if(s.Total==0&&!s.Saved&&!s.Absent)try{s.Hint=SystemStateDetector.DetectState(item.Tag);}catch{}
  return s;
 }
 public static bool HasBackup(string tag){try{using(var k=Registry.LocalMachine.OpenSubKey(Store+@"\"+tag))return k!=null;}catch{return false;}}

 // ---------- cópia e restauração ----------
 static string Pack(string s)=>Convert.ToBase64String(Encoding.UTF8.GetBytes(s));
 static string Unpack(string s)=>Encoding.UTF8.GetString(Convert.FromBase64String(s));
 static string Freeze(Spot s){
  using(var k=s.Root.OpenSubKey(s.Path)){
   string head=s.RootId+"¦"+Pack(s.Path)+"¦"+Pack(s.Name)+"¦";
   var v=k?.GetValue(s.Name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);if(v==null)return head+"none¦";
   var kind=k.GetValueKind(s.Name);
   switch(kind){
    case RegistryValueKind.DWord:case RegistryValueKind.QWord:return head+kind+"¦"+Convert.ToInt64(v).ToString(CultureInfo.InvariantCulture);
    case RegistryValueKind.String:case RegistryValueKind.ExpandString:return head+kind+"¦"+Pack((string)v);
    case RegistryValueKind.MultiString:return head+kind+"¦"+Pack(string.Join("\0",(string[])v));
    case RegistryValueKind.Binary:return head+kind+"¦"+Convert.ToBase64String((byte[])v);
    default:throw new InvalidDataException();
   }
  }
 }
 static RegistryKey RootOf(string id)=>id=="M"?Registry.LocalMachine:id=="A"?Registry.Users:throw new InvalidDataException();
 static void Thaw(string line){
  var a=line.Split('¦');string path=Unpack(a[1]),name=Unpack(a[2]);var root=RootOf(a[0]);
  if(a[3]=="none"){using(var k=root.OpenSubKey(path,true))k?.DeleteValue(name,false);return;}
  object v;var kind=(RegistryValueKind)Enum.Parse(typeof(RegistryValueKind),a[3]);
  switch(kind){
   case RegistryValueKind.DWord:v=unchecked((int)long.Parse(a[4],CultureInfo.InvariantCulture));break;
   case RegistryValueKind.QWord:v=long.Parse(a[4],CultureInfo.InvariantCulture);break;
   case RegistryValueKind.MultiString:v=Unpack(a[4]).Split('\0');break;
   case RegistryValueKind.Binary:v=Convert.FromBase64String(a[4]);break;
   default:v=Unpack(a[4]);break;
  }
  using(var k=root.CreateSubKey(path))k.SetValue(name,v,kind);
 }
 // Primeiro nível que ainda não existe. Na volta, só apagamos o que foi criado e ficou vazio.
 static string FirstMissing(Spot s){
  var parts=s.Path.Split('\\');string at="";
  foreach(var p in parts){at=at==""?p:at+@"\"+p;using(var k=s.Root.OpenSubKey(at))if(k==null)return at;}
  return null;
 }
 static bool Prune(RegistryKey root,string path){
  string[] subs;
  using(var k=root.OpenSubKey(path)){if(k==null)return true;subs=k.GetSubKeyNames();}
  bool clear=true;foreach(var n in subs)clear&=Prune(root,path+@"\"+n);
  using(var k=root.OpenSubKey(path))if(!clear||k.ValueCount>0)return false;
  root.DeleteSubKey(path,false);return true;
 }
 static bool Running(string id){try{using(var c=new System.ServiceProcess.ServiceController(id))return c.Status==System.ServiceProcess.ServiceControllerStatus.Running;}catch{return false;}}
 static bool SameSpot(string line,Spot s){var a=line.Split('¦');return a[0]=="v"&&a[1]==s.RootId&&Unpack(a[2]).Equals(s.Path,StringComparison.OrdinalIgnoreCase)&&Unpack(a[3]).Equals(s.Name,StringComparison.OrdinalIgnoreCase);}
 static string[] Copies(string except){
  var all=new List<string>();
  using(var k=Registry.LocalMachine.OpenSubKey(Store))foreach(var n in k?.GetSubKeyNames()??new string[0])if(!n.Equals(except,StringComparison.OrdinalIgnoreCase))using(var c=k.OpenSubKey(n))all.AddRange(c?.GetValue("Dados") as string[]??new string[0]);
  return all.ToArray();
 }
 static void Keep(string tag,IEnumerable<Spot> spots,IEnumerable<string> services){
  if(HasBackup(tag))return;
  var others=Copies(tag);
  var lines=new List<string>();var made=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var s in spots){
   // Dois ajustes podem mexer no mesmo valor. O original é sempre o de antes do primeiro.
   lines.Add(others.FirstOrDefault(x=>SameSpot(x,s))??"v¦"+Freeze(s));
   var miss=FirstMissing(s);if(miss!=null&&made.Add(s.RootId+miss))lines.Add("k¦"+s.RootId+"¦"+Pack(miss));
   foreach(var x in others.Where(x=>x.StartsWith("k¦"+s.RootId+"¦",StringComparison.Ordinal))){string key=Unpack(x.Split('¦')[2]);if((s.Path+@"\").StartsWith(key+@"\",StringComparison.OrdinalIgnoreCase)&&made.Add(s.RootId+key))lines.Add(x);}
  }
  foreach(var id in services){string head="s¦"+Pack(id)+"¦",known=others.FirstOrDefault(x=>x.StartsWith(head,StringComparison.Ordinal));if(known!=null){lines.Add(known);continue;}int m=ServiceMode(id);if(m>=0)lines.Add("s¦"+Pack(id)+"¦"+m+"¦"+(Running(id)?1:0));}
  using(var k=Registry.LocalMachine.CreateSubKey(Store+@"\"+tag)){
   k.SetValue("Dados",lines.ToArray(),RegistryValueKind.MultiString);k.SetValue("Quando",DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));k.Flush();
  }
  using(var k=Registry.LocalMachine.OpenSubKey(Store+@"\"+tag))if(!((k?.GetValue("Dados") as string[])??new string[0]).SequenceEqual(lines))throw new IOException("A cópia anterior não foi gravada.");
 }
 static void GiveBack(string tag,Result r){
  string[] lines;using(var k=Registry.LocalMachine.OpenSubKey(Store+@"\"+tag))lines=k?.GetValue("Dados") as string[];
  if(lines==null)throw new InvalidDataException("Cópia ausente.");
  var others=Copies(tag);
  foreach(var line in lines.Where(x=>x.StartsWith("v¦",StringComparison.Ordinal)))Try(r,()=>{
   var a=line.Split('¦');string was=line.Substring(2);var spot=new Spot{Root=RootOf(a[1]),RootId=a[1],Path=Unpack(a[2]),Name=Unpack(a[3])};
   if(Freeze(spot)==was||others.Any(x=>SameSpot(x,spot)))return 0;
   Thaw(was);return 0;});
  foreach(var line in lines.Where(x=>x.StartsWith("s¦",StringComparison.Ordinal))){
   var a=line.Split('¦');if(others.Any(x=>x.StartsWith("s¦"+a[1]+"¦",StringComparison.Ordinal)))continue;string id=Unpack(a[1]);int mode=int.Parse(a[2],CultureInfo.InvariantCulture);
   Try(r,()=>SetService(id,mode));if(a[3]=="1"&&mode!=4&&!Running(id))Exec("sc.exe","start \""+id+"\"");
  }
  foreach(var line in lines.Where(x=>x.StartsWith("k¦",StringComparison.Ordinal)).Reverse()){var a=line.Split('¦');try{Prune(RootOf(a[1]),Unpack(a[2]));}catch{}}
  if(r.Failed==0)Registry.LocalMachine.DeleteSubKeyTree(Store+@"\"+tag,false);
 }

 // ---------- execução ----------
 public static Func<string,string,int> Exec=RunHidden;
 static int RunHidden(string exe,string args){
  string dir=Environment.SystemDirectory,file=exe=="powershell.exe"?Path.Combine(dir,@"WindowsPowerShell\v1.0\powershell.exe"):Path.Combine(dir,exe);
  using(var p=new Process{StartInfo=new ProcessStartInfo(file,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=dir}}){
   p.OutputDataReceived+=(s,e)=>{};p.ErrorDataReceived+=(s,e)=>{};
   p.Start();p.BeginOutputReadLine();p.BeginErrorReadLine();
   if(!p.WaitForExit(600000)){try{p.Kill();}catch{}throw new TimeoutException("O comando passou de 10 minutos.");}
   return p.ExitCode;
  }
 }
 // 0 feito, 1 não se aplica a este PC.
 static void Try(Result r,Func<int> step){
  try{if(step()==0)r.Good++;else r.Skipped++;}
  catch(Exception e){r.Failed++;if(r.Message=="")r.Message=e is UnauthorizedAccessException||e is System.Security.SecurityException?"Bloqueado pelo Windows":e.Message;}
 }
 static int SetService(string id,int mode){
  if(ServiceMode(id)==-1)return 1;
  if(ServiceMode(id)==mode)return 0;
  Exec("sc.exe","config \""+id+"\" start= "+(mode==2?"auto":mode==12?"delayed-auto":mode==3?"demand":mode==4?"disabled":throw new InvalidDataException()));
  if(ServiceMode(id)!=mode){
   using(var k=Registry.LocalMachine.OpenSubKey(Services+id,true)){k.SetValue("Start",mode==12?2:mode,RegistryValueKind.DWord);if(mode==12)k.SetValue("DelayedAutoStart",1,RegistryValueKind.DWord);else if(mode==2)k.DeleteValue("DelayedAutoStart",false);}
   if(ServiceMode(id)!=mode)throw new IOException("O serviço "+id+" não mudou.");
  }
  if(mode==4&&Running(id))Exec("sc.exe","stop \""+id+"\"");
  return 0;
 }
 static void Run(Op op,string sid,Result r){
  switch(op.K){
   case 'S':{
    var want=Value(op);int n=0;
    foreach(var s in Spots(op,sid).ToArray()){n++;Try(r,()=>{
     using(var k=s.Root.CreateSubKey(s.Path)){if(k==null)throw new IOException("Chave indisponível.");k.SetValue(s.Name,want,op.A[3]=="SZ"?RegistryValueKind.String:RegistryValueKind.DWord);}
     if(!Same(ReadValue(s),want))throw new IOException("O valor não foi mantido pelo Windows.");return 0;});}
    if(n==0)r.Skipped++;return;
   }
   case 'D':foreach(var s in Spots(op,sid).ToArray())Try(r,()=>{using(var k=s.Root.OpenSubKey(s.Path,true)){if(k==null||k.GetValue(s.Name)==null)return 1;k.DeleteValue(s.Name,false);}return 0;});return;
   case 'X':foreach(var s in Spots(op,sid).ToArray())Try(r,()=>{using(var k=s.Root.OpenSubKey(s.Path))if(k==null)return 1;s.Root.DeleteSubKeyTree(s.Path,false);return 0;});return;
   case 'V':Try(r,()=>SetService(op.A[0],int.Parse(op.A[1],CultureInfo.InvariantCulture)));return;
   case 'T':Try(r,()=>{
    if(Exec("schtasks.exe","/query /tn \""+op.A[0]+"\"")!=0)return 1;
    if(Exec("schtasks.exe","/change /tn \""+op.A[0]+"\" "+(op.A[1]=="1"?"/enable":"/disable"))!=0)throw new IOException("Tarefa agendada protegida pelo Windows.");return 0;});return;
   case 'C':Try(r,()=>{
    int code=Exec(op.A[0],op.A[1]);if(code==0||code==3010)return 0;
    if(op.A[2]=="t"||op.A[0]=="dism.exe")return 1;throw new IOException(op.A[0]+" devolveu o código "+code+".");});return;
   case 'P':Try(r,()=>{
    int code=Exec("powershell.exe","-NoProfile -NonInteractive -Command \""+op.A[0].Replace("\"","\\\"")+"\"");
    if(code!=0)throw new IOException("O PowerShell devolveu o código "+code+".");return 0;});return;
   default:throw new InvalidDataException();
  }
 }
 public static Result Apply(Item item,string sid){
  var r=new Result{Tag=item.Tag};
  try{
   if(item.Update)foreach(var other in All.Where(x=>x.Update&&x!=item&&HasBackup(x.Tag)))Revert(other,sid);
   Keep(item.Tag,item.On.Where(o=>o.K=='S'||o.K=='D').SelectMany(o=>Spots(o,sid)),item.On.Where(o=>o.K=='V').Select(o=>o.A[0]));
  }catch(Exception e){r.Failed++;r.Message="Nada foi alterado: "+e.Message;return r;}
  foreach(var op in item.On)try{Run(op,sid,r);}catch(Exception e){r.Failed++;if(r.Message=="")r.Message=e.Message;}
  if(r.Good==0){var undo=new Result();try{GiveBack(item.Tag,undo);}catch{}if(r.Message=="")r.Message="Não se aplica a este PC.";}
  return r;
 }
 public static Result Revert(Item item,string sid){
  var r=new Result{Tag=item.Tag};
  try{
   bool saved=HasBackup(item.Tag);if(saved)GiveBack(item.Tag,r);
   foreach(var op in item.Off)if(!saved||op.K=='T'||op.K=='C'||op.K=='P')Run(op,sid,r);
  }catch(Exception e){r.Failed++;if(r.Message=="")r.Message=e.Message;}
  return r;
 }

 // ---------- serviços, políticas, inicialização e limpeza do PC ----------
 static readonly HashSet<string> Vital=new HashSet<string>(("RpcSs DcomLaunch RpcEptMapper LSM SamSs PlugPlay Power ProfSvc SystemEventsBroker BrokerInfrastructure CoreMessagingRegistrar gpsvc Schedule EventLog EventSystem Winmgmt CryptSvc TrustedInstaller WinDefend WdNisSvc MDCoreSvc MpsSvc mpssvc BFE SecurityHealthService wscsvc Sense AppXSvc ClipSVC StateRepository UserManager Dhcp Dnscache nsi netprofm NlaSvc LanmanWorkstation AudioEndpointBuilder Audiosrv DeviceInstall msiserver VaultSvc KeyIso sppsvc WaaSMedicSvc Appinfo TimeBrokerSvc SgrmBroker").Split(' '),StringComparer.OrdinalIgnoreCase);
 public static bool CanService(string id){
  if(string.IsNullOrEmpty(id)||!System.Text.RegularExpressions.Regex.IsMatch(id,@"^[\w.\-$ ]{1,100}$")||Vital.Contains(id)||Vital.Contains(id.Split('_')[0]))return false;
  try{using(var k=Registry.LocalMachine.OpenSubKey(Services+id))return k?.GetValue("Type") is int t&&(t&0x30)!=0;}catch{return false;}
 }
 static Result Service(string id,string verb){
  var r=new Result{Tag=id};if(!CanService(id)){r.Failed=1;r.Message="Serviço essencial ou inexistente.";return r;}
  if(verb=="undo"){Try(r,()=>{GiveBack("svc "+id,r);return 0;});return r;}
  if(verb=="start"||verb=="stop"){
   Try(r,()=>{bool on=verb=="start";Exec("sc.exe",verb+" \""+id+"\"");for(int i=0;i<40&&Running(id)!=on;i++)System.Threading.Thread.Sleep(250);if(Running(id)!=on)throw new IOException("O serviço não mudou de estado. Ele pode depender de outros.");return 0;});return r;
  }
  int mode;if(!int.TryParse(verb,out mode))throw new InvalidDataException();
  Try(r,()=>{Keep("svc "+id,new Spot[0],new[]{id});return SetService(id,mode);});return r;
 }
 public sealed class Policy{public string Hive,Path,Name,Group,Title;}
 public static readonly Policy[] Policies=RyData.Policies.Split('\n').Select(x=>x.TrimEnd('\r').Split('¦')).Where(a=>a.Length==5).Select(a=>new Policy{Hive=a[0],Path=a[1],Name=a[2],Group=a[3],Title=a[4]}).ToArray();
 public static object PolicyValue(Policy p,string sid){try{return ReadValue(Place(p.Hive,p.Path,p.Name,sid));}catch{return null;}}
 static Result DropPolicy(int i,string sid){
  var p=Policies[i];var r=new Result{Tag=p.Name};var s=Place(p.Hive,p.Path,p.Name,sid);
  Try(r,()=>{if(ReadValue(s)==null)return 1;Keep("pol "+i,new[]{s},new string[0]);using(var k=s.Root.OpenSubKey(s.Path,true))k.DeleteValue(s.Name,false);if(ReadValue(s)!=null)throw new IOException("A política voltou.");return 0;});return r;
 }
 public static readonly string[][] Junk={
  new[]{"wtemp","Temporários do Windows",@"%windir%\Temp"},
  new[]{"wudl","Downloads do Windows Update",@"%windir%\SoftwareDistribution\Download"},
  new[]{"wer","Relatórios de erro",@"%programdata%\Microsoft\Windows\WER\ReportQueue",@"%programdata%\Microsoft\Windows\WER\ReportArchive",@"%programdata%\Microsoft\Windows\WER\Temp",@"%windir%\LiveKernelReports"},
  new[]{"logs","Registros antigos do sistema",@"%windir%\Logs\CBS",@"%windir%\Logs\DISM",@"%windir%\Panther"},
  new[]{"pre","Prefetch",@"%windir%\Prefetch"}
 };
 public static long Measure(string dir){
  long n=0;try{
   var d=new DirectoryInfo(dir);if(!d.Exists||d.Attributes.HasFlag(FileAttributes.ReparsePoint))return 0;
   foreach(var f in d.EnumerateFiles())try{n+=f.Length;}catch{}
   foreach(var s in d.EnumerateDirectories())n+=Measure(s.FullName);
  }catch{}return n;
 }
 // Nunca segue atalhos de pasta. Arquivos em uso ficam onde estão.
 public static long Sweep(string dir,TimeSpan age,bool top=true){
  long n=0;try{
   var d=new DirectoryInfo(dir);if(!d.Exists||d.Attributes.HasFlag(FileAttributes.ReparsePoint))return 0;
   foreach(var f in d.GetFiles())try{if(DateTime.UtcNow-f.LastWriteTimeUtc<age)continue;long size=f.Length;if(f.IsReadOnly)f.IsReadOnly=false;f.Delete();n+=size;}catch{}
   foreach(var s in d.GetDirectories())n+=Sweep(s.FullName,age,false);
   if(!top&&d.GetFileSystemInfos().Length==0)try{d.Delete();}catch{}
  }catch{}return n;
 }
 static Result Clean(string id){
  var r=new Result{Tag=id};var row=Junk.First(x=>x[0]==id);long freed=0;
  bool wu=id=="wudl"&&Running("wuauserv");if(wu){Exec("sc.exe","stop wuauserv");for(int i=0;i<40&&Running("wuauserv");i++)System.Threading.Thread.Sleep(250);}
  foreach(var p in row.Skip(2))freed+=Sweep(Environment.ExpandEnvironmentVariables(p),id=="wtemp"?TimeSpan.FromHours(24):TimeSpan.Zero);
  if(wu)Exec("sc.exe","start wuauserv");
  r.Good=1;r.Message=Logic.F(freed/1048576d," MB liberados");return r;
 }
 const string Approved=@"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";
 static Result Boot(string area,string name,bool on){
  var r=new Result{Tag=name};if(!new[]{"Run","Run32","StartupFolder"}.Contains(area)||!StartupEntry.Valid(name))throw new InvalidDataException();
  Try(r,()=>{WriteBoot(Registry.LocalMachine,area,name,on);return 0;});return r;
 }
 public static void WriteBoot(RegistryKey root,string area,string name,bool on){
  var b=new byte[12];b[0]=(byte)(on?2:3);if(!on)BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()).CopyTo(b,4);
  using(var k=root.CreateSubKey(Approved+area)){k.SetValue(name,b,RegistryValueKind.Binary);if(!((k.GetValue(name) as byte[])??new byte[0]).SequenceEqual(b))throw new IOException("O Windows não manteve a mudança.");}
 }
 public static bool BootOn(RegistryKey root,string area,string name){try{using(var k=root.OpenSubKey(Approved+area)){var b=k?.GetValue(name) as byte[];return b==null||b.Length==0||(b[0]&1)==0;}}catch{return true;}}

 // ---------- processo com permissão de administrador ----------
 static string tokenNow="";
 static void Report(string name,string text){using(var k=Registry.LocalMachine.CreateSubKey(Base))k.SetValue(name,tokenNow+"\n"+text);}
 public static string Hear(string name,string token){try{using(var k=Registry.LocalMachine.OpenSubKey(Base)){var s=k?.GetValue(name) as string;return s!=null&&s.StartsWith(token+"\n",StringComparison.Ordinal)?s.Substring(token.Length+1):null;}}catch{return null;}}
 public static Result[] Results(string text)=>(text??"").Split('\n').Select(x=>x.Split('¦')).Where(a=>a.Length==5).Select(a=>new Result{Tag=Unpack(a[0]),Good=int.Parse(a[1]),Failed=int.Parse(a[2]),Skipped=int.Parse(a[3]),Message=Unpack(a[4])}).ToArray();
 static string Line(Result r)=>string.Join("¦",Pack(r.Tag),r.Good,r.Failed,r.Skipped,Pack(r.Message));
 public static string Order(string verb,string token,IEnumerable<string> items,string sid=null)=>"--ajustes "+verb+" "+(sid??Sid)+" "+token+" "+Pack(string.Join("\n",items)).Replace('+','-').Replace('/','_').Replace('=','.');
 public static int Host(string[] a){
  if(!IsAdmin)return 5;if(a.Length!=5)return 2;
  string verb=a[1],sid=a[2];
  if(!System.Text.RegularExpressions.Regex.IsMatch(sid,@"^S-1-[0-9\-]{3,180}$")||!System.Text.RegularExpressions.Regex.IsMatch(a[3],"^[0-9a-f]{32}$"))return 2;
  using(var k=Registry.Users.OpenSubKey(sid))if(k==null)return 3;
  tokenNow=a[3];return Work(verb,sid,Unpack(a[4].Replace('-','+').Replace('_','/').Replace('.','=')).Split('\n'));
 }
 internal static int Work(string verb,string sid,string[] items){
  var done=new List<string>();int i=0,bad=0;
  if(verb=="on"||verb=="mix"&&items.Any(x=>x.StartsWith("+"))){Report("Andamento","Criando ponto de restauração…");var point=new RestoreSession();point.Begin("Vértice "+Build.Version+" · Ajustes");point.End();}
  foreach(var raw in items){
   string x=raw,act=verb;if(verb=="mix"){if(raw.Length<2||raw[0]!='+'&&raw[0]!='-')return 2;act=raw[0]=='+'?"on":"off";x=raw.Substring(1);}
   var item=act=="on"||act=="off"?Find(x):null;if((act=="on"||act=="off")&&item==null)return 2;
   Report("Andamento",++i+" de "+items.Length+"   ·   "+(item?.Title??"Aguarde"));
   Result r;
   switch(act){
    case "on":r=Apply(item,sid);break;
    case "off":r=Revert(item,sid);break;
    case "svc":{var p=x.Split('¦');r=Service(p[0],p[1]);break;}
    case "pol":r=DropPolicy(int.Parse(x,CultureInfo.InvariantCulture),sid);break;
    case "polback":r=new Result{Tag=x};{int n=int.Parse(x,CultureInfo.InvariantCulture);if(n<0||n>=Policies.Length)return 2;var hold=r;Try(hold,()=>{GiveBack("pol "+n,hold);return 0;});}break;
    case "boot":{var p=x.Split('¦');r=Boot(p[0],p[1],p[2]=="1");break;}
    case "clean":r=Clean(x);break;
    case "net":r=new Result{Tag="net"};Run(new Op{K='C',A=new[]{"netsh.exe","int ip reset","t"}},sid,r);Run(new Op{K='C',A=new[]{"netsh.exe","winsock reset",""}},sid,r);break;
    case "nat":{var p=x.Split('¦');int n=int.Parse(p[0],CultureInfo.InvariantCulture),v=int.Parse(p[1],CultureInfo.InvariantCulture);r=new Result{Tag=p[0]};Try(r,()=>{Engine.WriteFor(sid,n,v);return 0;});break;}
    default:return 2;
   }
   if(r.Failed>0)bad++;done.Add(Line(r));
  }
  Report("Resultado",string.Join("\n",done));return bad>0?1:0;
 }
}

// 2.4 • Telas dos ajustes trazidos do RyTuneX.
partial class Shell {
 bool native,rySaving,ryLoading;string ryNote="",ryStep="",ryFind="";int ryMode=-1;
 readonly HashSet<string> ryPick=new HashSet<string>();
 Dictionary<string,Ry.State> ryState;TextBlock ryLive;
 static readonly string[] RyLevels={"","Moderado","Cuidado","Visual"};
 static readonly string[] RyColors={Mint,"93B9E5",Amber,Violet};
 static string SelfPath=>Assembly.GetExecutingAssembly().Location;

 // Uma única permissão do Windows por lote. Devolve null se a pessoa recusar.
 async Task<Ry.Result[]> AsAdmin(string verb,IEnumerable<string> items,Action<string> progress=null){
  string token=Guid.NewGuid().ToString("N");
  try{
   using(var p=Process.Start(new ProcessStartInfo(SelfPath,Ry.Order(verb,token,items)){UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden,WorkingDirectory=Environment.SystemDirectory})){
    if(p==null)return null;
    while(!await Task.Run(()=>p.WaitForExit(350))){var s=Ry.Hear("Andamento",token);if(s!=null)progress?.Invoke(s);}
    var text=Ry.Hear("Resultado",token);if(text==null)throw new IOException("O ajudante terminou sem resultado. Código "+p.ExitCode+".");
    return Ry.Results(text);
   }
  }catch(System.ComponentModel.Win32Exception e)when(e.NativeErrorCode==1223){return null;}
 }
 bool Blocked24()=>testing||doing||serviceBusy||runningSetup||backupBusy||rySaving||recovering23;
 void AdminRestart(){
  if(Blocked24()){Notice("Administrador","Aguarde a operação atual.");return;}
  try{Process.Start(new ProcessStartInfo(SelfPath){UseShellExecute=true,Verb="runas"});Close();}catch{Notice("Administrador","Permissão recusada. O Vértice continua como estava.");}
 }
 static IEnumerable<Ry.Item> RyOf(int tabId)=>Ry.All.Where(x=>x.Page==tabId);
 async void RyLoad(){
  if(ryLoading)return;ryLoading=true;
  try{string sid=Ry.Sid;ryState=await Task.Run(()=>{if(Pc.Now==null)try{Pc.Load();}catch{}return Ry.All.ToDictionary(x=>x.Tag,x=>Ry.Read(x,sid));});}
  catch{ryState=Ry.All.ToDictionary(x=>x.Tag,x=>new Ry.State());ryNote="Não foi possível ler os ajustes do Windows.";}
  finally{ryLoading=false;if(!closed&&(page=="Início"||page=="Otimizar"||page=="Privacidade"||page=="Recursos"||page=="Busca"||page=="Rede"&&dnsTab==3))Again();}
 }
 static readonly HashSet<string> GameExtra=new HashSet<string>("MouseHoverTime NDU ServiceTimeouts Hibernation ErrorReporting StickyKeys WindowsTransparency".Split(' '));
 static Ry.Item[] GameSystem()=>Ry.All.Where(x=>!x.Update&&x.Level!=2&&x.Why==null&&(x.Rec||GameExtra.Contains(x.Tag))).ToArray();
 static int[] GameAccount()=>Engine.Section("Otimizar").Where(i=>Engine.Items[i].DefaultFor(2)).ToArray();
 static void SaveReport(bool on,Ry.Item[] items,List<Ry.Result> all,Dictionary<string,Ry.State> now){
  try{Plan.Save(Path.Combine(Setup.Root,"ajustes-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt"),"Vértice "+Build.Version+"   "+(on?"Aplicar":"Desfazer")+"\r\n"+string.Join("\r\n",items.Select(x=>{var r=all.FirstOrDefault(z=>z.Tag==x.Tag);return x.Tag+"   |   "+x.Title+"   |   "+now[x.Tag].Text+(r==null?"":"   |   feitos "+r.Good+", falhas "+r.Failed+", não se aplica "+r.Skipped+"   |   "+r.Message)+(now[x.Tag].Part?"   |   diferentes: "+now[x.Tag].Missing:"")+(now[x.Tag].Locked>0?"   |   protegidos contra leitura: "+now[x.Tag].Locked:"");})));}catch{}
 }
 [DllImport("user32.dll",EntryPoint="SystemParametersInfoW",SetLastError=true)]static extern bool SpiArray(uint action,uint param,int[] data,uint flags);
 [DllImport("user32.dll",EntryPoint="SystemParametersInfoW",SetLastError=true)]static extern bool SpiValue(uint action,uint param,IntPtr data,uint flags);
 // Mouse, teclado e menus guardam o valor na sessão. Sem isto a mudança só valeria no próximo login.
 static void LiveInput(){
  try{
   int Get(string key,string name,int fallback){using(var k=Registry.CurrentUser.OpenSubKey(@"Control Panel\"+key))return int.TryParse(k?.GetValue(name) as string,out int v)?v:fallback;}
   SpiArray(4,0,new[]{Get("Mouse","MouseThreshold1",6),Get("Mouse","MouseThreshold2",10),Get("Mouse","MouseSpeed",1)},0);
   SpiValue(23,(uint)Math.Max(0,Math.Min(3,Get("Keyboard","KeyboardDelay",1))),IntPtr.Zero,0);SpiValue(11,(uint)Math.Max(0,Math.Min(31,Get("Keyboard","KeyboardSpeed",31))),IntPtr.Zero,0);
   SpiValue(107,(uint)Math.Max(0,Math.Min(4000,Get("Desktop","MenuShowDelay",400))),IntPtr.Zero,0);
  }catch{}
 }
 async void RestartExplorer(){
  try{
   int session=Process.GetCurrentProcess().SessionId;
   foreach(var p in Process.GetProcessesByName("explorer"))using(p)if(p.SessionId==session)try{p.Kill();}catch{}
   for(int i=0;i<12;i++){await Task.Delay(400);if(Process.GetProcessesByName("explorer").Any())return;}
   if(!Ry.IsAdmin)Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe")){UseShellExecute=true});
   else Notice("Explorer","Se a barra de tarefas não voltar, pressione Ctrl+Shift+Esc e execute explorer.");
  }catch{Notice("Explorer","Reinicie o Explorador pelo Gerenciador de Tarefas.");}
 }

 // ---------- políticas ----------
 string polNote="";
 async void PolicyRun(string verb,int i,Ry.Policy p){
  if(Blocked24()||!Ask("Políticas",(verb=="pol"?"Remover":"Devolver")+" a política\n"+p.Title+"?\n\nO valor atual fica guardado. O Windows pedirá permissão."))return;
  rySaving=true;Go(page);
  try{var r=await AsAdmin(verb,new[]{i.ToString()});ryState=null;polNote=r==null?"Permissão recusada.":r.All(x=>x.Failed==0)?p.Title+"   ·   "+(verb=="pol"?"removida e conferida.":"devolvida."):p.Title+"   ·   "+r[0].Message;}
  catch(Exception e){polNote="Não concluído: "+e.Message;}finally{rySaving=false;if(!closed)Go(page);}
 }

 // ---------- rede ----------
 async void NetRun(int k){
  if(Blocked24())return;
  if(k>0&&!Ask("Rede",k==1?"A internet vai cair por alguns segundos. Continuar?":"Redefinir TCP/IP e Winsock? Configurações de IP fixo serão perdidas e o PC precisará ser reiniciado."))return;
  rySaving=true;ryStep="Aguardando o Windows…";ryNote="";Go(page);
  try{
   if(k==2){var r=await AsAdmin("net",new[]{"x"});ryNote=r==null?"Permissão recusada.":r.All(x=>x.Failed==0)?"Rede redefinida. Reinicie o PC.":"Não concluído: "+r[0].Message;}
   else{int code=await Task.Run(()=>k==0?Ry.Exec("ipconfig.exe","/flushdns"):Ry.Exec("ipconfig.exe","/release")+Ry.Exec("ipconfig.exe","/renew"));ryNote=code==0?(k==0?"Cache DNS limpo.":"Endereço renovado."):"O Windows devolveu o código "+code+". Com IP fixo, a renovação não se aplica.";}
  }catch(Exception e){ryNote="Não concluído: "+e.Message;}finally{rySaving=false;if(!closed)Go(page);}
 }

 // ---------- serviços ----------
 sealed class Svc{public string Id,Name;public bool On;public int Mode;}
 Svc[] svcList;string svcFind="";int svcShow;
 async void SvcLoad(){
  try{svcList=await Task.Run(()=>System.ServiceProcess.ServiceController.GetServices().Select(c=>{using(c){bool on=false;try{on=c.Status==System.ServiceProcess.ServiceControllerStatus.Running;}catch{}return new Svc{Id=c.ServiceName,Name=c.DisplayName,On=on,Mode=Ry.ServiceMode(c.ServiceName)};}}).OrderBy(x=>x.Name).ToArray());}catch{svcList=new Svc[0];}
  if(!closed&&page=="Serviços")Go(page);
 }
 async void SvcRun(Svc x,string verb){
  if(Blocked24())return;
  string what=verb=="undo"?"Voltar ao modo original":verb=="start"?"Iniciar":verb=="stop"?"Parar":"Mudar para "+ServiceCare.Describe(int.Parse(verb)).ToLower(Logic.Pt);
  if(!Ask("Serviços",what+"\n"+x.Name+" ("+x.Id+")?"+(verb=="4"?"\n\nProgramas que dependem dele podem parar de funcionar.":"")))return;
  rySaving=true;careNote="";Go(page);
  try{var r=await AsAdmin("svc",new[]{x.Id+"¦"+verb});careNote=r==null?"Permissão recusada.":r.All(z=>z.Failed==0)?x.Name+"   ·   conferido: "+ServiceCare.Describe(Ry.ServiceMode(x.Id))+".":x.Name+"   ·   "+r[0].Message;}
  catch(Exception e){careNote="Não concluído: "+e.Message;}finally{rySaving=false;svcList=null;if(!closed)Go(page);}
 }

 // ---------- processos ----------
 static readonly HashSet<string> KeepAlive=new HashSet<string>("csrss wininit winlogon services lsass lsaiso smss system registry svchost dwm fontdrvhost msmpeng nissrv securityhealthservice sihost ctfmon conhost runtimebroker idle secure".Split(' ').Concat(new[]{"memory compression"}),StringComparer.OrdinalIgnoreCase);
 bool CanKill(string name)=>!KeepAlive.Contains(name)&&!name.Equals(Process.GetCurrentProcess().ProcessName,StringComparison.OrdinalIgnoreCase);
 async void KillGroup(string name){
  if(Blocked24()||!CanKill(name))return;
  if(name.Equals("explorer",StringComparison.OrdinalIgnoreCase)){if(Ask("Processos","Reiniciar o Explorador do Windows?"))RestartExplorer();return;}
  if(!Ask("Encerrar","Encerrar todos os processos de "+name+"?\n\nTrabalho não salvo nesse programa será perdido."))return;
  int left=await Task.Run(()=>{
   foreach(var p in Process.GetProcessesByName(name))using(p)try{p.Kill();p.WaitForExit(3000);}catch{}
   return Process.GetProcessesByName(name).Length;
  });
  if(left>0)Notice("Processos",left+" continuam abertos. Podem precisar de administrador ou reabrir sozinhos.");
  processes=null;if(!closed&&page=="Processos")Go(page);
 }

 // ---------- inicialização ----------
 async void BootRun(RegistryKey root,string area,string name,bool on){
  if(Blocked24()||!Ask("Inicialização",(on?"Ativar":"Desativar")+" "+name+" ao ligar o PC?"))return;
  rySaving=true;
  try{
   if(root==Registry.CurrentUser){Ry.WriteBoot(root,area,name,on);startNote=name+"   ·   conferido.";}
   else{var r=await AsAdmin("boot",new[]{area+"¦"+name+"¦"+(on?"1":"0")});startNote=r==null?"Permissão recusada.":r[0].Failed==0?name+"   ·   "+(on?"ativado":"desativado")+" e conferido.":name+"   ·   "+r[0].Message;}
  }catch(Exception e){startNote="Não concluído: "+e.Message;}finally{rySaving=false;if(!closed)Go(page);}
 }
 void AddStartup(){
  if(Blocked24())return;var d=new OpenFileDialog{Title="Programa para abrir com o Windows",Filter="Programas|*.exe",CheckFileExists=true};if(d.ShowDialog(this)!=true)return;
  try{
   string name=Path.GetFileNameWithoutExtension(d.FileName);
   using(var k=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")){if(k.GetValue(name)!=null)throw new IOException("já existe uma entrada com esse nome.");k.SetValue(name,"\""+d.FileName+"\"",RegistryValueKind.String);}
   startNote=name+"   ·   adicionado.";
  }catch(Exception e){startNote="Não adicionado: "+e.Message;}Go(page);
 }

 // ---------- aplicativos da loja e limpeza ----------
 sealed class StoreApp{public string Name,Full;}
 StoreApp[] storeApps;readonly HashSet<string> storePick=new HashSet<string>();bool storeBusy;
 static readonly string[] KeepApps={"Microsoft.WindowsStore","Microsoft.StorePurchaseApp","Microsoft.DesktopAppInstaller","Microsoft.SecHealthUI","Microsoft.VCLibs","Microsoft.UI.Xaml","Microsoft.NET.","Microsoft.WindowsAppRuntime","MicrosoftCorporationII.WinAppRuntime","Microsoft.WinAppRuntime","Microsoft.LanguageExperiencePack","Microsoft.XboxIdentityProvider","Microsoft.GamingServices","MicrosoftWindows.","Microsoft.Windows.","windows.","Microsoft.PowerShell","Microsoft.Services.Store","NVIDIACorp.NVIDIAControlPanel","AdvancedMicroDevicesInc","RealtekSemiconductorCorp"};
 static StoreApp[] ReadStore(){
  var info=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),"-NoProfile -NonInteractive -Command \"[Console]::OutputEncoding=[Text.Encoding]::UTF8; Get-AppxPackage | Where-Object { -not $_.IsFramework -and -not $_.NonRemovable -and $_.SignatureKind -ne 'System' } | ForEach-Object { $_.Name + '|' + $_.PackageFullName }\""){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,StandardOutputEncoding=Encoding.UTF8};
  using(var p=Process.Start(info)){var text=p.StandardOutput.ReadToEndAsync();if(!p.WaitForExit(60000)){try{p.Kill();}catch{}throw new TimeoutException();}
   return text.Result.Split('\n').Select(x=>x.Trim().Split('|')).Where(a=>a.Length==2&&System.Text.RegularExpressions.Regex.IsMatch(a[1],@"^[\w.\-~]+$")&&!KeepApps.Any(k=>a[0].StartsWith(k,StringComparison.OrdinalIgnoreCase))).Select(a=>new StoreApp{Name=a[0],Full=a[1]}).OrderBy(a=>a.Name).ToArray();}
 }
 async void StoreLoad(){if(storeBusy)return;storeBusy=true;try{storeApps=await Task.Run(()=>ReadStore());}catch{storeApps=new StoreApp[0];cleanNote="Não foi possível ler os aplicativos da loja.";}finally{storeBusy=false;if(!closed&&page=="Debloat"&&cleanTab==0)Go(page);}}
 void StorePanel(){
  Info("Remove de verdade os aplicativos da Microsoft Store da sua conta. Os que o Windows e os jogos precisam não aparecem. Para ter de volta, instale pela Store.");
  if(storeBusy||storeApps==null){Info("Lendo os aplicativos…");if(!testing&&!storeBusy)StoreLoad();return;}
  Add(Row(Txt(storeApps.Length+" podem ser removidos",15,White,true),Pill("history","Atualizar",()=>{storeApps=null;Go(page);})));
  foreach(var item in storeApps){var x=item;bool on=storePick.Contains(x.Full);int dot=x.Name.IndexOf('.');
   Add(ItemRow(dot>0?x.Name.Substring(dot+1):x.Name,x.Name,Check(on,x.Name,()=>{if(!storePick.Add(x.Full))storePick.Remove(x.Full);Again();}),"package"),7);}
  Fixed(Row(Txt(storePick.Count+" para remover",15,White,true),Enable(Pill("trash-2","Remover",StoreRemove,true),storePick.Count>0)));
 }
 async void StoreRemove(){
  if(Blocked24())return;var list=storeApps.Where(x=>storePick.Contains(x.Full)).ToArray();
  if(list.Length==0||!Ask("Remover aplicativos",string.Join("\n",list.Take(20).Select(x=>"•  "+x.Name))+"\n\nOs dados desses aplicativos serão apagados e isso não pode ser desfeito. Remover?"))return;
  doing=true;storeBusy=true;cleanNote="Removendo…";Go(page);
  try{
   await Task.Run(()=>{foreach(var x in list)Ry.Exec("powershell.exe","-NoProfile -NonInteractive -Command \"Remove-AppxPackage -Package '"+x.Full+"'\"");});
   storeApps=await Task.Run(()=>ReadStore());var left=list.Where(x=>storeApps.Any(z=>z.Full==x.Full)).ToArray();
   cleanNote=(list.Length-left.Length)+" de "+list.Length+" removidos e conferidos."+(left.Length>0?" Continuam: "+string.Join(", ",left.Select(x=>x.Name)):"");storePick.Clear();
  }catch(Exception e){cleanNote="Não concluído: "+e.Message;storeApps=null;}
  finally{doing=false;storeBusy=false;if(!closed)Go(page);}
 }
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern int SHEmptyRecycleBin(IntPtr window,string root,uint flags);
 static string[][] UserJunk(){
  var web=new List<string>();
  foreach(var b in new[]{@"%localappdata%\Google\Chrome\User Data",@"%localappdata%\Microsoft\Edge\User Data",@"%localappdata%\BraveSoftware\Brave-Browser\User Data"})try{foreach(var d in Directory.GetDirectories(Environment.ExpandEnvironmentVariables(b)))foreach(var c in new[]{"Cache","Code Cache","GPUCache"})web.Add(Path.Combine(d,c));}catch{}
  try{foreach(var d in Directory.GetDirectories(Environment.ExpandEnvironmentVariables(@"%localappdata%\Mozilla\Firefox\Profiles")))web.Add(Path.Combine(d,"cache2"));}catch{}
  return new[]{
   new[]{"temp","Temporários da sua conta","%TEMP%"},
   new[]{"web","Cache dos navegadores"}.Concat(web).ToArray(),
   new[]{"shader","Cache de vídeo dos jogos",@"%localappdata%\D3DSCache",@"%localappdata%\AMD\DxCache",@"%localappdata%\AMD\DxcCache",@"%localappdata%\AMD\VkCache",@"%localappdata%\NVIDIA\DXCache",@"%localappdata%\NVIDIA\GLCache"},
   new[]{"dump","Registros de falhas de programas",@"%localappdata%\CrashDumps"},
   new[]{"net","Cache de internet do Windows",@"%localappdata%\Microsoft\Windows\INetCache"}
  };
 }
 Dictionary<string,long> junkSize;readonly HashSet<string> junkPick=new HashSet<string>();bool junkBusy;
 async void JunkLoad(){if(junkBusy)return;junkBusy=true;try{junkSize=await Task.Run(()=>UserJunk().Concat(Ry.Junk).ToDictionary(x=>x[0],x=>x.Skip(2).Sum(p=>Ry.Measure(Environment.ExpandEnvironmentVariables(p)))));}catch{junkSize=new Dictionary<string,long>();}finally{junkBusy=false;if(!closed&&page=="Debloat"&&cleanTab==1)Go(page);}}
 void JunkPanel(){
  Info("Apaga só arquivos que o Windows e os programas recriam. Senhas, histórico e documentos ficam. Arquivos em uso são pulados. Feche jogos e navegadores antes.");
  if(junkBusy||junkSize==null){Info("Medindo…");if(!testing&&!junkBusy)JunkLoad();return;}
  foreach(var row in UserJunk().Concat(Ry.Junk)){
   string id=row[0];bool on=junkPick.Contains(id);long size;junkSize.TryGetValue(id,out size);
   string tip=id=="shader"?"   ·   o primeiro carregamento dos jogos fica mais lento":id=="pre"?"   ·   programas abrem mais devagar nas primeiras vezes":Ry.Junk.Any(x=>x[0]==id)?"   ·   pede administrador":"";
   Add(ItemRow(row[1],Logic.F(size/1048576d," MB")+tip,Check(on,row[1],()=>{if(!junkPick.Add(id))junkPick.Remove(id);Again();}),"trash-2"),7);
  }
  Add(ItemRow("Lixeira","Esvazia a lixeira de todos os discos. Não dá para desfazer.",Pill("trash-2","Esvaziar",()=>{if(!Blocked24()&&Ask("Lixeira","Apagar para sempre tudo o que está na Lixeira?")){int c=SHEmptyRecycleBin(new WindowInteropHelper(this).Handle,null,7);cleanNote=c==0?"Lixeira esvaziada.":"A Lixeira já estava vazia.";Go(page);}}),"trash-2"),7);
  Fixed(Row(Txt(Logic.F(junkPick.Sum(x=>junkSize.ContainsKey(x)?junkSize[x]:0)/1048576d," MB selecionados"),15,White,true),Enable(Pill("trash-2","Limpar",JunkClean,true),junkPick.Count>0)));
 }
 async void JunkClean(){
  if(Blocked24()||!Ask("Limpeza","Apagar os arquivos selecionados? Eles não vão para a Lixeira."))return;
  var mine=UserJunk().Where(x=>junkPick.Contains(x[0])).ToArray();var system=Ry.Junk.Where(x=>junkPick.Contains(x[0])).Select(x=>x[0]).ToArray();
  doing=true;junkBusy=true;cleanNote="Limpando…";Go(page);
  try{
   long n=await Task.Run(()=>mine.Sum(x=>x.Skip(2).Sum(p=>Ry.Sweep(Environment.ExpandEnvironmentVariables(p),x[0]=="temp"?TimeSpan.FromHours(24):TimeSpan.Zero))));
   cleanNote=Logic.F(n/1048576d," MB liberados na sua conta.");
   if(system.Length>0){var r=await AsAdmin("clean",system);cleanNote+=r==null?" A parte do sistema foi recusada.":"\n"+string.Join("\n",r.Select(x=>Ry.Junk.First(z=>z[0]==x.Tag)[1]+"   ·   "+x.Message));}
  }catch(Exception e){cleanNote="Não concluído: "+e.Message;}
  finally{doing=false;junkBusy=false;junkPick.Clear();junkSize=null;if(!closed)Go(page);}
 }

 // ---------- reparo e segurança ----------
 static bool? Flag(string path,string name,Func<object,bool> ok){try{using(var k=Registry.LocalMachine.OpenSubKey(path)){var v=k?.GetValue(name);return v==null?(bool?)null:ok(v);}}catch{return null;}}
 void RepairTools(){
  Add(H("Ferramentas do Windows"),22);
  Add(ItemRow("Memória RAM","Testa os pentes na próxima inicialização. Salve seu trabalho.",Light("Agendar",()=>OpenLocal("MdSched.exe")),"memory-stick"),8);
  Add(ItemRow("Pontos de restauração","Crie um ponto ou volte a um anterior.",Light("Abrir",()=>OpenLocal("SystemPropertiesProtection.exe")),"history"),8);
  Add(ItemRow("Otimizar unidades","TRIM em SSD e desfragmentação em HD.",Light("Abrir",()=>OpenLocal("dfrgui.exe")),"hard-drive"),8);
  Add(ItemRow("Eventos do Windows","Registro de erros e travamentos.",Light("Abrir",()=>OpenLocal("eventvwr.exe")),"list-checks"),8);
  Add(H("Proteção"),22);
  const string fw=@"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\";
  void Shield(string t,bool? on,string uri)=>Add(ItemRow(t,on==true?"Ligado":on==false?"Desligado":"Sem leitura",Light("Abrir",()=>OpenSettings(uri)),on==true?"circle-check":"info"),7);
  Shield("Antivírus do Windows",Ry.ServiceMode("WinDefend")<0?(bool?)null:snap.running==null?(bool?)null:SvcOn("WinDefend"),"windowsdefender://threat");
  Shield("Proteção em tempo real",Flag(@"SOFTWARE\Microsoft\Windows Defender\Real-Time Protection","DisableRealtimeMonitoring",v=>Equals(v,0))??(SvcOn("WinDefend")?true:(bool?)null),"windowsdefender://threatsettings");
  Shield("Proteção contra adulteração",Flag(@"SOFTWARE\Microsoft\Windows Defender\Features","TamperProtection",v=>v is int n&&(n&1)==1),"windowsdefender://threatsettings");
  Shield("Firewall",Flag(fw+"StandardProfile","EnableFirewall",v=>Equals(v,1)),"windowsdefender://network");
  Shield("Controle de Conta de Usuário",Flag(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System","EnableLUA",v=>Equals(v,1)),"ms-settings:windowsdefender");
  Shield("SmartScreen",Flag(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer","SmartScreenEnabled",v=>!"Off".Equals(v as string,StringComparison.OrdinalIgnoreCase))??true,"windowsdefender://appbrowser");
  string mp=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"Windows Defender\MpCmdRun.exe");
  Add(ItemRow("Verificação rápida","Procura ameaças nos locais mais comuns.",Enable(Pill("shield-check","Verificar",()=>Console24("Verificação rápida","\""+mp+"\" -Scan -ScanType 1")),!doing&&File.Exists(mp)),"shield-check"));
  Add(ItemRow("Definições de vírus","Baixa a lista mais recente.",Enable(Pill("history","Atualizar",()=>Console24("Definições de vírus","\""+mp+"\" -SignatureUpdate")),!doing&&File.Exists(mp)),"history"));
 }
 static bool SvcOn(string id){try{using(var c=new System.ServiceProcess.ServiceController(id))return c.Status==System.ServiceProcess.ServiceControllerStatus.Running;}catch{return false;}}
 // Abre a ferramenta do Windows em uma janela visível, que só fecha quando a pessoa aperta uma tecla.
 async void Console24(string name,string command){
  if(Blocked24()||!Ask("Reparo",name+"\n\n"+command+"\n\nAbre uma janela do Windows com permissão de administrador. Pode demorar. Continuar?"))return;
  doing=true;opsNote=name+"   ·   em execução na outra janela.";Go(page);
  try{int code=await RunTool(Tool("cmd.exe","/d /s /c \"title Vertice & "+command+" & echo. & pause\"",true));opsNote=name+"   ·   janela encerrada. O resultado foi mostrado nela.";}
  catch{opsNote="Permissão recusada ou ferramenta indisponível.";}
  finally{doing=false;if(!closed&&page=="Reparo")Go(page);}
 }

 // ---------- teste de carga ----------
 System.Threading.CancellationTokenSource stress;string stressNote="";int stressMinutes=5;bool stressRam;
 async void StressRun(bool ram){
  if(Blocked24()||stress!=null)return;
  if(!Ask("Teste de estabilidade","O PC vai ficar lento e mais quente por "+stressMinutes+" minutos. Você pode parar a qualquer momento. Começar?"))return;
  stress=new System.Threading.CancellationTokenSource(TimeSpan.FromMinutes(stressMinutes));stressRam=ram;var clock=Stopwatch.StartNew();
  stressNote="Preparando…";Go(page);int errors=-1;
  try{
   var job=Task.Run(()=>Load24.Run(stress.Token,ram));
   while(!job.IsCompleted){await Task.Delay(1000);stressNote=(ram?"Processador e memória":"Processador")+"   ·   "+clock.Elapsed.ToString(@"mm\:ss")+" de "+stressMinutes+":00   ·   "+Load24.Errors+" erros";if(page=="Hardware"&&stressLive!=null)stressLive.Text=stressNote;}
   errors=await job;
  }catch(Exception e){stressNote="Interrompido: "+e.Message;}
  finally{stress.Dispose();stress=null;stressLive=null;}
  if(errors>=0)stressNote=errors==0?"Nenhum erro em "+clock.Elapsed.ToString(@"mm\:ss")+". Testes mais longos dão mais certeza.":errors+" erros de cálculo ou memória. O PC está instável: reveja overclock, XMP e temperatura.";
  if(!closed&&page=="Hardware")Again();
 }

 // ---------- manutenção interna ----------
 // A versão 2.3 podia deixar uma cópia presa quando o Windows recusava a mudança, e o item nunca mais era oferecido.
 static int FreeStuck(){int n=0;try{var e=Engine.Live();for(int i=0;i<Engine.Items.Length;i++)if(Engine.Backup(i)>=-1&&e.ArchiveIfUnchanged(i))n++;}catch{}return n;}
 static string OwnMemory(){try{using(var p=Process.GetCurrentProcess())return Logic.F(p.PrivateMemorySize64/1048576d," MB reservados")+"   ·   "+Logic.F(p.WorkingSet64/1048576d," MB em uso");}catch{return "Sem leitura";}}
}
static class Load24 {
 static int errors;public static int Errors=>errors;
 public static int Run(System.Threading.CancellationToken stop,bool ram){
  errors=0;double Work(int seed){double x=seed+1;for(int i=1;i<200000;i++)x=Math.Sqrt(x*x+i)*1.0000001+Math.Sin(x)*1e-3;return x;}
  double right=Work(7);var list=new List<System.Threading.Thread>();int cpu=Math.Max(1,Environment.ProcessorCount-(ram?1:0));
  for(int i=0;i<cpu;i++){var t=new System.Threading.Thread(()=>{while(!stop.IsCancellationRequested)if(Work(7)!=right)System.Threading.Interlocked.Increment(ref errors);}){IsBackground=true,Priority=System.Threading.ThreadPriority.BelowNormal};t.Start();list.Add(t);}
  if(ram)Memory(stop);
  foreach(var t in list)t.Join();return errors;
 }
 static void Memory(System.Threading.CancellationToken stop){
  const int size=64*1024*1024/8;var r=SystemData.Ram();int blocks=(int)Math.Max(1,Math.Min(512,(r[1]-r[0])*1024*.6/64));var all=new List<long[]>();
  try{for(int i=0;i<blocks&&!stop.IsCancellationRequested;i++)all.Add(new long[size]);}catch(OutOfMemoryException){}
  long seed=0x5DEECE66DL;
  while(!stop.IsCancellationRequested){
   seed=unchecked(seed*6364136223846793005L+1442695040888963407L);
   foreach(var b in all){if(stop.IsCancellationRequested)break;for(int i=0;i<b.Length;i++)b[i]=seed^i;}
   foreach(var b in all){if(stop.IsCancellationRequested)break;for(int i=0;i<b.Length;i++)if(b[i]!=(seed^i)){if(stop.IsCancellationRequested)break;System.Threading.Interlocked.Increment(ref errors);}}
  }
  all.Clear();GC.Collect();
 }
}

sealed class Link:IDisposable{
 public sealed class Reply{public int Status;public double First,Total,Server,Handshake=-1;public Dictionary<string,string> Head=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);public string Text="";}
 public sealed class Refused:Exception{public readonly int Code;public readonly double Wait;public Refused(int code,double wait){Code=code;Wait=wait;}}
 const int ConnectMs=6000,IoMs=15000,Block=65536;
 static readonly byte[] Filler=Enumerable.Repeat((byte)'0',Block).ToArray();
 readonly Uri root;readonly byte[] buf=new byte[Block];int at,end;bool used;
 System.Net.Sockets.TcpClient tcp;Stream wire;volatile bool dead;
 public string Family="";double shake=-1;
 public Link(Uri address){root=address;}
 static double Ms(long from)=>(Stopwatch.GetTimestamp()-from)*1000d/Stopwatch.Frequency;
 static Uri ProxyFor(Uri u){try{var p=WebRequest.GetSystemWebProxy();if(p==null||p.IsBypassed(u))return null;var x=p.GetProxy(u);return x==null||x.Host==u.Host?null:x;}catch{return null;}}
 // IPv4 primeiro, com prazo curto: um IPv6 quebrado no roteador não pode travar o teste.
 System.Net.Sockets.TcpClient Dial(string host,int port){
  Exception last=null;
  foreach(var ip in Dns.GetHostAddresses(host).OrderBy(a=>a.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork?0:1)){
   var c=new System.Net.Sockets.TcpClient(ip.AddressFamily){NoDelay=true};
   try{
    long began=Stopwatch.GetTimestamp();var wait=c.BeginConnect(ip,port,null,null);
    if(!wait.AsyncWaitHandle.WaitOne(ConnectMs))throw new System.Net.Sockets.SocketException(10060);
    c.EndConnect(wait);shake=Ms(began);c.ReceiveTimeout=c.SendTimeout=IoMs;Family=ip.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork?"IPv4":"IPv6";return c;
   }catch(Exception e){last=e;c.Close();if(dead)break;}
  }
  throw last??new System.Net.Sockets.SocketException(11001);
 }
 void Open(){
  Shut();at=end=0;used=false;
  var proxy=ProxyFor(root);tcp=proxy==null?Dial(root.Host,root.Port):Dial(proxy.Host,proxy.Port);wire=tcp.GetStream();
  if(root.Scheme!="https")return;
  if(proxy!=null){Send("CONNECT "+root.Host+":"+root.Port+" HTTP/1.1\r\nHost: "+root.Host+"\r\n\r\n");var r=new Reply();Headers(r,0);if(r.Status!=200)throw new Refused(r.Status,0);at=end=0;}
  var ssl=new System.Net.Security.SslStream(wire,false);ssl.AuthenticateAsClient(root.Host,null,System.Security.Authentication.SslProtocols.Tls12,false);wire=ssl;
 }
 void Send(string s){var b=Encoding.ASCII.GetBytes(s);wire.Write(b,0,b.Length);wire.Flush();}
 bool Fill(){at=0;end=wire.Read(buf,0,buf.Length);return end>0;}
 int Next(){if(at==end&&!Fill())throw new EndOfStreamException();return buf[at++];}
 // A Cloudflare manda Server-Timing em duas linhas: uma com o tempo do servidor, outra com dados da rede. Valem as duas.
 string Line(){var s=new StringBuilder();int c;while((c=Next())!='\n'){if(c!='\r')s.Append((char)c);if(s.Length>16384)throw new InvalidDataException();}return s.ToString();}
 void Headers(Reply r,long from){
  do{
   r.Head.Clear();if(at==end&&!Fill())throw new EndOfStreamException();r.First=Ms(from);
   var top=Line().Split(' ');if(top.Length<2||!top[0].StartsWith("HTTP/")||!int.TryParse(top[1],out r.Status))throw new InvalidDataException();
   string h;while((h=Line())!=""){int i=h.IndexOf(':');if(i>0){string k=h.Substring(0,i),v=h.Substring(i+1).Trim(),old;r.Head[k]=r.Head.TryGetValue(k,out old)?old+", "+v:v;}}
  }while(r.Status/100==1);
 }
 public static double ServerTime(string head){
  double sum=0;
  foreach(System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(head??"",@"(?:^|,\s*)(cfReq(?:uest)?Dur(?:ation)?|cfSpeed[a-zA-Z]*);\s*dur=([0-9.]+)",System.Text.RegularExpressions.RegexOptions.IgnoreCase)){
   double v;if(!double.TryParse(m.Groups[2].Value,NumberStyles.Float,CultureInfo.InvariantCulture,out v)||v<=.01)continue;
   if(m.Groups[1].Value.StartsWith("cfReq",StringComparison.OrdinalIgnoreCase))return v;sum+=v;
  }return sum;
 }
 // Uma conexão ociosa pode ter sido encerrada pelo servidor. Só nesse caso o pedido é repetido, em uma nova.
 public Reply Ask(string path,long upload=-1,Action<int> moved=null,bool text=false){
  for(int attempt=0;;attempt++){
   if(dead)throw new OperationCanceledException();
   bool fresh=wire==null;if(fresh)Open();bool reused=used;used=true;
   try{var r=Once(path,upload,moved,text);if(!reused)r.Handshake=shake;return r;}
   catch(Refused){throw;}
   catch(Exception)when(reused&&attempt==0&&!dead){Shut();}
   catch{Shut();throw;}
  }
 }
 Reply Once(string path,long upload,Action<int> moved,bool text){
  var r=new Reply();long from=Stopwatch.GetTimestamp();
  Send((upload<0?"GET ":"POST ")+path+" HTTP/1.1\r\nHost: "+root.Authority+"\r\nUser-Agent: Mozilla/5.0 (Windows NT 10.0; Win64; x64) Vertice/2.5\r\nAccept: */*\r\nReferer: "+root.GetLeftPart(UriPartial.Authority)+"/\r\nCache-Control: no-store\r\n"+
   (upload<0?"":"Content-Type: text/plain;charset=UTF-8\r\nContent-Length: "+upload+"\r\n")+"Connection: keep-alive\r\n\r\n");
  for(long left=upload;left>0;){int n=(int)Math.Min(left,Block);wire.Write(Filler,0,n);left-=n;moved?.Invoke(n);}
  if(upload>0)wire.Flush();
  Headers(r,from);string v;
  r.Server=ServerTime(r.Head.TryGetValue("Server-Timing",out v)?v:null);
  var body=text?new MemoryStream():null;bool close=r.Head.TryGetValue("Connection",out v)&&v.Equals("close",StringComparison.OrdinalIgnoreCase);
  Action<long> take=left=>{while(left>0){if(at==end&&!Fill())throw new EndOfStreamException();int n=(int)Math.Min(left,end-at);if(body!=null&&body.Length<65536)body.Write(buf,at,n);at+=n;left-=n;if(upload<0)moved?.Invoke(n);}};
  if(r.Head.TryGetValue("Transfer-Encoding",out v)&&v.IndexOf("chunked",StringComparison.OrdinalIgnoreCase)>=0){
   for(;;){long size=Convert.ToInt64(Line().Split(';')[0].Trim(),16);if(size==0){while(Line()!=""){}break;}take(size);Line();}
  }else if(r.Head.TryGetValue("Content-Length",out v))take(long.Parse(v,CultureInfo.InvariantCulture));
  else if(r.Status!=204){close=true;while(at<end||Fill()){int n=end-at;if(body!=null&&body.Length<65536)body.Write(buf,at,n);at=end;if(upload<0)moved?.Invoke(n);}}
  r.Total=Ms(from);if(body!=null)r.Text=Encoding.UTF8.GetString(body.ToArray());if(close)Shut();
  if(r.Status/100!=2){double wait;throw new Refused(r.Status,r.Head.TryGetValue("Retry-After",out v)&&double.TryParse(v,NumberStyles.Float,CultureInfo.InvariantCulture,out wait)?Math.Max(0,wait):1);}
  return r;
 }
 void Shut(){try{wire?.Dispose();}catch{}try{tcp?.Close();}catch{}wire=null;tcp=null;}
 public void Dispose(){dead=true;Shut();}
}

sealed class SpeedRun:IDisposable{
 public sealed class Step{public char Kind;public long Bytes;public int Count;public bool Always;public Step(char kind,long bytes,int count,bool always=false){Kind=kind;Bytes=bytes;Count=count;Always=always;}}
 public sealed class Sample{public bool Down;public long Bytes;public double Ms,Mbps;}
 const double FinishMs=1000,MinimumMs=10,LoadedMs=250,LimitMs=100000;const int LoadedEvery=400,LoadedKeep=20,LossPackets=100,Retries=3;
 public static readonly Uri Cloudflare=new Uri("https://speed.cloudflare.com");
 // 'L' latência, 'D' download, 'U' upload.
 public static readonly Step[] Plan={new Step('L',0,2),new Step('D',100000,1,true),new Step('L',0,20),new Step('D',100000,9),new Step('L',0,2),new Step('D',1000000,8),new Step('L',0,2),new Step('U',100000,8),new Step('L',0,2),new Step('U',1000000,6),new Step('L',0,2),new Step('D',10000000,6),new Step('L',0,2),new Step('U',10000000,4),new Step('L',0,2),new Step('D',25000000,4),new Step('L',0,2),new Step('U',25000000,4),new Step('L',0,2),new Step('D',100000000,3),new Step('L',0,2),new Step('U',50000000,3),new Step('L',0,2),new Step('D',250000000,2)};
 readonly Uri root;readonly Step[] plan;readonly bool loss;readonly object gate=new object();
 readonly System.Threading.CancellationTokenSource stop=new System.Threading.CancellationTokenSource();
 readonly System.Threading.ManualResetEventSlim go=new System.Threading.ManualResetEventSlim(true);
 readonly List<double> idle=new List<double>(),sideDown=new List<double>(),sideUp=new List<double>();
 readonly List<Sample> samples=new List<Sample>();
 readonly List<Link> links=new List<Link>();
 long movedDown,movedUp;
 public volatile string Phase="Conectando",Problem="",Note="",Ip="",Network="",City="",Colo="",Family="";
 public volatile bool Done,Running;public volatile int Active;/* 0 nada, 1 download, 2 upload */
 double progress;double? packetLoss;public readonly DateTime When=DateTime.Now;
 public SpeedRun(Uri address=null,Step[] steps=null,bool measureLoss=true){root=address??Cloudflare;plan=steps??Plan;loss=measureLoss;}
 public bool Paused=>!go.IsSet;
 public void Pause(){go.Reset();}public void Resume(){go.Set();}
 public void Cancel(){stop.Cancel();go.Set();lock(links)foreach(var l in links)l.Dispose();}
 public void Dispose(){Cancel();}
 public long MovedDown=>System.Threading.Interlocked.Read(ref movedDown);public long MovedUp=>System.Threading.Interlocked.Read(ref movedUp);
 public volatile string Raw="";
 public double Progress{get{lock(gate)return progress;}}
 public Sample[] Samples{get{lock(gate)return samples.ToArray();}}
 public static double Percentile(IEnumerable<double> all,double at){
  var v=all.OrderBy(x=>x).ToArray();if(v.Length==0)return -1;double i=(v.Length-1)*at;int lo=(int)Math.Floor(i),hi=(int)Math.Ceiling(i);return v[lo]+(v[hi]-v[lo])*(i-lo);
 }
 public static double JitterOf(IList<double> v){if(v.Count<2)return -1;double s=0;for(int i=1;i<v.Count;i++)s+=Math.Abs(v[i]-v[i-1]);return s/(v.Count-1);}
 double Speed(bool down){lock(gate)return Percentile(samples.Where(x=>x.Down==down&&x.Ms>=MinimumMs).Select(x=>x.Mbps),.9);}
 T Of<T>(Func<T> read){lock(gate)return read();}
 static List<double> Tail(List<double> v)=>v.Skip(Math.Max(0,v.Count-LoadedKeep)).ToList();
 public double Down=>Speed(true);public double Up=>Speed(false);
 public double Latency=>Of(()=>Percentile(idle,.5));public double Jitter=>Of(()=>JitterOf(idle));
 public double LatencyDown=>Of(()=>Percentile(Tail(sideDown),.5));public double LatencyUp=>Of(()=>Percentile(Tail(sideUp),.5));
 public double JitterDown=>Of(()=>JitterOf(Tail(sideDown)));public double JitterUp=>Of(()=>JitterOf(Tail(sideUp)));
 public double Loss=>Of(()=>packetLoss??-1);

 static double Grade(double v,double[] limits,double[] points){int i=0;while(i<limits.Length&&v>=limits[i])i++;return points[i];}
 // Nota AIM, a mesma tabela publicada pela Cloudflare. Devolve de 0 (ruim) a 4 (ótima), ou -1 sem dados.
 public static int[] Scores(double down,double up,double latency,double jitter,double loadedDown,double loadedUp,double lossPercent){
  if(latency<0)return new[]{-1,-1,-1};
  double lat=Grade(latency,new double[]{10,20,50,100,500},new double[]{20,10,5,0,-10,-20});
  double more=Math.Max(loadedDown,loadedUp);bool hasMore=more>=0;
  double rise=hasMore?Grade(more-latency,new double[]{10,20,50,100,500},new double[]{20,10,5,0,-10,-20}):0;
  double lost=lossPercent<0?0:Grade(lossPercent/100,new[]{.01,.05,.25,.5},new double[]{10,5,0,-10,-20});
  double jit=jitter<0?0:Grade(jitter,new double[]{10,20,100,500},new double[]{10,5,0,-10,-20});
  double dn=down<0?0:Grade(down,new double[]{1,10,50,100},new double[]{0,5,10,20,30});
  Func<double,double[],int> rank=(sum,limits)=>{int i=0;sum=Math.Max(0,sum);while(i<limits.Length&&sum>=limits[i])i++;return i;};
  return new[]{down<0||!hasMore?-1:rank(lat+lost+dn+rise,new double[]{15,20,40,60}),!hasMore?-1:rank(lat+lost+rise,new double[]{5,15,25,30}),!hasMore||jitter<0?-1:rank(lat+jit+lost+rise,new double[]{5,15,25,40})};
 }
 public int[] Score=>Scores(Down,Up,Latency,Jitter,LatencyDown,LatencyUp,Loss);

 Link Connect(){var l=new Link(root);lock(links){if(stop.IsCancellationRequested)throw new OperationCanceledException();links.Add(l);}return l;}
 void Hold(){go.Wait(stop.Token);stop.Token.ThrowIfCancellationRequested();}
 const double DeltaMax=15,DeltaServerMax=150,DeltaWeight=.75;double delta;
 public static double Refine(double delta,double first,double server,double handshake){
  if(server<=0||handshake<=0)return delta;double extra=Math.Max(0,first-handshake)-server;
  return extra>0&&extra<=DeltaMax&&extra<=server&&server<=DeltaServerMax?delta*(1-DeltaWeight)+extra*DeltaWeight:delta;
 }
 double Ping(Link.Reply r){lock(gate)delta=Refine(delta,r.First,r.Server,r.Handshake);double p=r.First-r.Server-delta;return p<=1?Math.Max(0,r.First-r.Server):p;}
 // Resposta curta e conhecida: {"chave":"texto"} ou {"chave":123}.
 public static string Field(string json,string key){var m=System.Text.RegularExpressions.Regex.Match(json??"","\""+key+"\"\\s*:\\s*(?:\"((?:[^\"\\\\]|\\\\.)*)\"|(\\d+))");return m.Groups[2].Success?m.Groups[2].Value:System.Text.RegularExpressions.Regex.Unescape(m.Groups[1].Value);}
 void Identify(Link l){
  try{
   string all=l.Ask("/meta",text:true).Text,colo=System.Text.RegularExpressions.Regex.Match(all,"\"colo\"\\s*:\\s*(\\{[^}]*\\}|\"[A-Z]{3}\")").Groups[1].Value,mine=colo==""?all:all.Replace(colo,"");
   Ip=Field(mine,"clientIp");string number=Field(mine,"asn");Network=Field(mine,"asOrganization")+(number==""?"":"   ·   AS"+number);City=Field(colo,"city");Colo=colo.StartsWith("{")?Field(colo,"iata"):colo.Trim('"');
  }catch(Exception e)when(!(e is OperationCanceledException)){}
 }
 void SideProbe(Func<bool> busy,List<double> side){
  Link l=null;
  try{l=Connect();while(busy()&&!stop.IsCancellationRequested){var w=Stopwatch.StartNew();var r=l.Ask("/__down?bytes=0");if(!busy())break;lock(side)side.Add(Ping(r));int rest=LoadedEvery-(int)w.ElapsedMilliseconds;if(rest>0)System.Threading.Thread.Sleep(rest);}}
  catch{}finally{l?.Dispose();}
 }
 public void Run(){
  Running=true;var clock=Stopwatch.StartNew();
  try{
   var main=Connect();Identify(main);Family=main.Family;
   bool endDown=false,endUp=false;double total=plan.Length+(loss?1:0);
   for(int i=0;i<plan.Length;i++){
    var s=plan[i];lock(gate)progress=i/total;
    if(s.Kind=='D'&&endDown||s.Kind=='U'&&endUp||s.Kind=='L'&&i>2&&endDown&&endUp)continue;
    if(clock.ElapsedMilliseconds>LimitMs&&samples.Any(x=>x.Down)&&samples.Any(x=>!x.Down)){Note="Conexão lenta: o teste parou no limite de tempo com o que já tinha medido.";break;}
    if(s.Kind=='L'){Phase="Latência";for(int k=0;k<s.Count;k++){Hold();var r=Patient(()=>main.Ask("/__down?bytes=0"));if(Raw==""){string h;r.Head.TryGetValue("Server-Timing",out h);Raw=(h??"sem Server-Timing")+" | primeiro byte "+r.First.ToString("0.0",CultureInfo.InvariantCulture);}lock(gate)idle.Add(Ping(r));}continue;}
    bool down=s.Kind=='D';Phase=(down?"Download":"Upload")+"   ·   "+Size(s.Bytes);
    var times=new List<double>();var side=new List<double>();bool busy=true;
    var probe=s.Bytes<1000000?null:Task.Factory.StartNew(()=>SideProbe(()=>System.Threading.Volatile.Read(ref busy),side),TaskCreationOptions.LongRunning);
    try{
     Active=down?1:2;
     for(int k=0;k<s.Count;k++){
      Hold();
      var r=Patient(()=>down?main.Ask("/__down?bytes="+s.Bytes,-1,n=>System.Threading.Interlocked.Add(ref movedDown,n)):main.Ask("/__up",s.Bytes,n=>System.Threading.Interlocked.Add(ref movedUp,n)));
      double ms=Math.Max(.01,down?r.Total-(r.First-Ping(r)):r.First);times.Add(ms);
      lock(gate){samples.Add(new Sample{Down=down,Bytes=s.Bytes,Ms=ms,Mbps=8*s.Bytes*1.005/1000/ms});progress=(i+(k+1d)/s.Count)/total;}
      if(k>=2&&times.Min()>FinishMs*2)break;
     }
    }catch(Link.Refused e)when(samples.Any(x=>x.Down==down)){Note="A Cloudflare recusou o arquivo de "+Size(s.Bytes)+" (HTTP "+e.Code+"). O resultado usa os tamanhos anteriores.";if(down)endDown=true;else endUp=true;}
    finally{System.Threading.Volatile.Write(ref busy,false);Active=0;}
    probe?.Wait(2500);
    if(times.Count>0){
     if(times.Min()>=LoadedMs)lock(gate)lock(side)(down?sideDown:sideUp).AddRange(side);
     if(!s.Always&&times.Min()>FinishMs){if(down)endDown=true;else endUp=true;}
    }
   }
   if(loss){Phase="Perda de pacotes";lock(gate)progress=plan.Length/total;var p=Task.Run(()=>MeasureLoss(stop.Token)).GetAwaiter().GetResult();lock(gate)packetLoss=p;}
   lock(gate)progress=1;Phase="Concluído";
  }catch(Exception e){Problem=stop.IsCancellationRequested?"Teste cancelado.":Explain(e);Phase=stop.IsCancellationRequested?"Cancelado":"Interrompido";}
  finally{lock(links)foreach(var l in links)l.Dispose();Running=false;Done=true;}
 }
 // Limite de pedidos (429) e falhas passageiras esperam um pouco e tentam de novo, como no site.
 Link.Reply Patient(Func<Link.Reply> ask){
  for(int n=0;;n++){
   double wait;
   try{return ask();}
   catch(Link.Refused e)when(n<Retries&&(e.Code==429||e.Code>=500)&&!stop.IsCancellationRequested){wait=Math.Min(8,Math.Max(1,e.Wait));}
   catch(Exception e)when(n<Retries-1&&(e is IOException||e is System.Net.Sockets.SocketException)&&!stop.IsCancellationRequested){wait=1;}
   stop.Token.WaitHandle.WaitOne(TimeSpan.FromSeconds(wait));stop.Token.ThrowIfCancellationRequested();
  }
 }
 public static string Explain(Exception error){
  for(var e=error;e!=null;e=e.InnerException){
   if(e is Link.Refused r)return r.Code==429?"A Cloudflare limitou os testes desta conexão por alguns minutos (HTTP 429). Aguarde e repita.":"O servidor respondeu HTTP "+r.Code+". Repita em alguns minutos.";
   if(e is System.Security.Authentication.AuthenticationException)return "A conexão segura foi recusada. Confira a data e a hora do Windows e se o antivírus inspeciona HTTPS.";
   if(e is System.Net.Sockets.SocketException s)switch(s.SocketErrorCode){
    case System.Net.Sockets.SocketError.HostNotFound:case System.Net.Sockets.SocketError.NoData:case System.Net.Sockets.SocketError.TryAgain:return "O endereço speed.cloudflare.com não foi encontrado. O DNS atual pode estar fora do ar ou bloqueando. Teste outro na aba DNS.";
    case System.Net.Sockets.SocketError.NetworkUnreachable:case System.Net.Sockets.SocketError.HostUnreachable:case System.Net.Sockets.SocketError.NetworkDown:return "O PC está sem rota para a internet. Confira o cabo ou o Wi-Fi.";
    case System.Net.Sockets.SocketError.TimedOut:return "O servidor demorou demais para responder. Confira a conexão e repita.";
    default:return "A conexão caiu durante o teste (código "+s.ErrorCode+"). Firewall ou antivírus podem estar bloqueando o Vértice.";
   }
  }
  return "O teste parou: "+error.GetBaseException().Message;
 }
 // Um ping a cada 20 ms, em dois destinos. Servidores públicos descartam pings por conta própria: só conta como perda da
 // conexão o que falta nos dois, então vale o menor resultado.
 static async Task<double?> MeasureLoss(System.Threading.CancellationToken ct){
  var all=await Task.WhenAll(LossTargets.Select(a=>LossTo(IPAddress.Parse(a),ct))).ConfigureAwait(false);var good=all.Where(x=>x>=0).ToArray();return good.Length==0?(double?)null:good.Min();
 }
 static readonly string[] LossTargets={"1.1.1.1","8.8.8.8"};
 static async Task<double> LossTo(IPAddress ip,System.Threading.CancellationToken ct){
  var wait=new List<Task<int>>();for(int i=0;i<LossPackets&&!ct.IsCancellationRequested;i++){wait.Add(SystemData.Probe(ip));await Task.Delay(20).ConfigureAwait(false);}
  var r=(await Task.WhenAll(wait).ConfigureAwait(false)).Where(x=>x>=-1).ToArray();return r.Length<10||!r.Any(x=>x>=0)?-1:100d*r.Count(x=>x<0)/r.Length;
 }
 public static string Size(long b)=>b<1000000?b/1000+" kB":b/1000000+" MB";

 // Histórico local, um arquivo por teste.
 public sealed class Past{public DateTime When;public double Down,Up,Latency,Jitter,Loss;public string City="";}
 public static string Encode(Past p)=>string.Join("|","VTV1",p.When.ToString("s",CultureInfo.InvariantCulture),N(p.Down),N(p.Up),N(p.Latency),N(p.Jitter),N(p.Loss),new string(p.City.Where(c=>c!='|'&&!char.IsControl(c)).Take(40).ToArray()));
 static string N(double v)=>v.ToString("0.###",CultureInfo.InvariantCulture);
 public static Past Decode(string s){
  var a=(s??"").Split('|');double D(int i)=>double.Parse(a[i],NumberStyles.Float,CultureInfo.InvariantCulture);
  if(a.Length!=8||a[0]!="VTV1")return null;
  try{return new Past{When=DateTime.ParseExact(a[1],"s",CultureInfo.InvariantCulture),Down=D(2),Up=D(3),Latency=D(4),Jitter=D(5),Loss=D(6),City=a[7]};}catch(FormatException){return null;}
 }
 public static string Folder=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Vertice","Velocidade");
 public void Save(){
  if(Down<0||Up<0)return;Directory.CreateDirectory(Folder);
  File.WriteAllText(Path.Combine(Folder,When.ToString("yyyyMMddHHmmssfff")+".vtv"),Encode(new Past{When=When,Down=Down,Up=Up,Latency=Latency,Jitter=Jitter,Loss=Loss,City=City}),new UTF8Encoding(false));
 }
 public static Past[] History(){
  try{return !Directory.Exists(Folder)?new Past[0]:new DirectoryInfo(Folder).GetFiles("*.vtv").Where(f=>f.Length<400).OrderByDescending(f=>f.Name).Take(12).Select(f=>Decode(File.ReadAllText(f.FullName))).Where(x=>x!=null).ToArray();}catch{return new Past[0];}
 }
}

// Compara servidores DNS com consultas reais, direto a cada um.
static class DnsRace{
 static readonly string[] Names={"google.com","youtube.com","riotgames.com","steampowered.com","discord.com","cloudflare.com","globo.com"};
 public static byte[] Query(ushort id,string name){
  var b=new List<byte>{(byte)(id>>8),(byte)id,1,0,0,1,0,0,0,0,0,0};
  foreach(var part in name.Split('.')){b.Add((byte)part.Length);b.AddRange(Encoding.ASCII.GetBytes(part));}
  b.AddRange(new byte[]{0,0,1,0,1});return b.ToArray();
 }
 public static bool Answers(byte[] r,ushort id)=>r!=null&&r.Length>=12&&r[0]==(byte)(id>>8)&&r[1]==(byte)id&&(r[2]&0x80)!=0&&(r[3]&15)==0&&(r[6]<<8|r[7])>0;
 public static double Ask(IPEndPoint server,string name,int timeout=1200){
  try{
   using(var u=new System.Net.Sockets.UdpClient(server.AddressFamily)){
    u.Client.ReceiveTimeout=timeout;u.Connect(server);ushort id=(ushort)(Guid.NewGuid().GetHashCode()&0xFFFF);var q=Query(id,name);var w=Stopwatch.StartNew();u.Send(q,q.Length);
    var from=new IPEndPoint(IPAddress.Any,0);while(w.ElapsedMilliseconds<timeout){var r=u.Receive(ref from);if(Answers(r,id))return w.Elapsed.TotalMilliseconds;}
   }
  }catch(System.Net.Sockets.SocketException){}return -1;
 }
 // Mediana de sete domínios. A primeira consulta aquece o cache do servidor e não conta.
 public static double Score(string address){
  IPAddress ip;if(!IPAddress.TryParse(address,out ip))return -1;var e=new IPEndPoint(ip,53);
  if(Ask(e,Names[0])<0&&Ask(e,Names[1])<0)return -1;
  foreach(var n in Names)Ask(e,n);
  var v=Names.Select(n=>Ask(e,n)).Where(x=>x>=0).ToArray();return v.Length<4?-1:SpeedRun.Percentile(v,.5);
 }
}

// Ping contínuo: mostra se a queda está dentro de casa ou depois do roteador.
sealed class PingWatch{
 public sealed class Lane{public string Name,Note;public IPAddress Ip;public readonly List<int> Data=new List<int>();}
 public const int Keep=120;
 public readonly List<Lane> Lanes=new List<Lane>();public volatile bool On;public DateTime Since;
 public static double Mean(List<int> d)=>d.Where(x=>x>=0).Select(x=>(double)x).DefaultIfEmpty(-1).Average();
 public static double Loss(List<int> d){int n=d.Count(x=>x>=-1);return n==0?-1:100d*d.Count(x=>x==-1)/n;}
 public static double Jitter(List<int> d)=>SpeedRun.JitterOf(d.Where(x=>x>=0).Select(x=>(double)x).ToList());
 public async Task Tick(){
  var r=await Task.WhenAll(Lanes.Select(l=>SystemData.Probe(l.Ip)));
  for(int i=0;i<r.Length;i++){var d=Lanes[i].Data;d.Add(r[i]);if(d.Count>Keep)d.RemoveAt(0);}
 }
 // 0 medindo, 1 estável, 2 problema local, 3 problema depois do roteador, 4 sem resposta
 public static int Verdict(List<int> local,List<int> outside){
  if(outside.Count<8)return 0;
  bool home=local.Any(x=>x>=0);double lossIn=home?Loss(local):0,lossOut=Loss(outside);
  if(!outside.Any(x=>x>=0))return 4;
  if(home&&(lossIn>1||Mean(local)>20||Jitter(local)>12))return 2;
  return lossOut>1||Jitter(outside)>15||Mean(outside)>90?3:1;
 }
}

// ---------- 2.5 • sensores ----------
// Placa de vídeo: leitura pelo próprio driver (AMD ADL ou NVIDIA NVML), sem administrador e sem instalar nada.
sealed class GpuSense:IDisposable{
 public sealed class Card{public string Name="";public double Temp=-1,Hot=-1,Load=-1,Fan=-1,Rpm=-1,Clock=-1,Mem=-1,Power=-1,Used=-1,Total=-1;}
 const string Adl="atiadlxx.dll",Nv="nvml.dll";const CallingConvention C=CallingConvention.Cdecl;
 delegate IntPtr Alloc(int size);
 [DllImport(Adl,CallingConvention=C),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int ADL2_Main_Control_Create(Alloc cb,int connected,ref IntPtr ctx);
 [DllImport(Adl,CallingConvention=C),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int ADL2_Main_Control_Destroy(IntPtr ctx);
 [DllImport(Adl,CallingConvention=C),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int ADL2_Adapter_NumberOfAdapters_Get(IntPtr ctx,ref int n);
 [DllImport(Adl,CallingConvention=C),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int ADL2_Adapter_AdapterInfo_Get(IntPtr ctx,IntPtr info,int size);
 [DllImport(Adl,CallingConvention=C),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int ADL2_Adapter_Active_Get(IntPtr ctx,int i,out int on);
 [DllImport(Adl,CallingConvention=C),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int ADL2_New_QueryPMLogData_Get(IntPtr ctx,int i,IntPtr data);
 [DllImport(Adl,CallingConvention=C),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int ADL2_OverdriveN_Temperature_Get(IntPtr ctx,int i,int type,ref int t);
 [DllImport(Adl,CallingConvention=C),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int ADL2_OverdriveN_PerformanceStatus_Get(IntPtr ctx,int i,[In,Out]int[] status);
 [DllImport(Adl,CallingConvention=C),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int ADL2_Overdrive5_Temperature_Get(IntPtr ctx,int i,int ctl,[In,Out]int[] t);
 [DllImport(Adl,CallingConvention=C),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int ADL2_Overdrive5_FanSpeed_Get(IntPtr ctx,int i,int ctl,[In,Out]int[] f);
 [DllImport(Adl,CallingConvention=C),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int ADL2_Overdrive6_CurrentPower_Get(IntPtr ctx,int i,int type,ref int w);
 [DllImport(Adl,CallingConvention=C),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int ADL2_Adapter_DedicatedVRAMUsage_Get(IntPtr ctx,int i,out int mb);
 [DllImport(Nv,CallingConvention=C),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int nvmlInit_v2();
 [DllImport(Nv,CallingConvention=C),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int nvmlShutdown();
 [DllImport(Nv,CallingConvention=C),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int nvmlDeviceGetHandleByIndex_v2(uint i,out IntPtr d);
 [DllImport(Nv,CallingConvention=C),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int nvmlDeviceGetName(IntPtr d,[Out]byte[] name,uint n);
 [DllImport(Nv,CallingConvention=C),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int nvmlDeviceGetTemperature(IntPtr d,int type,out uint t);
 [DllImport(Nv,CallingConvention=C),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int nvmlDeviceGetUtilizationRates(IntPtr d,[Out]uint[] u);
 [DllImport(Nv,CallingConvention=C),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int nvmlDeviceGetFanSpeed(IntPtr d,out uint p);
 [DllImport(Nv,CallingConvention=C),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int nvmlDeviceGetPowerUsage(IntPtr d,out uint mw);
 [DllImport(Nv,CallingConvention=C),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int nvmlDeviceGetClockInfo(IntPtr d,int type,out uint mhz);
 [DllImport(Nv,CallingConvention=C),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int nvmlDeviceGetMemoryInfo(IntPtr d,[Out]ulong[] m);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern IntPtr LoadLibraryW(string path);
 // AdapterInfo: Size, Index, UDID[256], Bus, Dev, Func, Vendor, Nome[256], Tela[256], ...
 const int Path256=256,InfoSize=4+4+256+16+256+256+4+4+256*3+4,BusAt=264,NameAt=280,Sensors=256;
 static readonly Alloc Give=n=>Marshal.AllocHGlobal(n);
 readonly object gate=new object();IntPtr ctx;bool amd,nv,closed;string why="";
 readonly List<KeyValuePair<int,string>> cards=new List<KeyValuePair<int,string>>();
 public string Why=>why;
 public GpuSense(){
  try{
   if(ADL2_Main_Control_Create(Give,1,ref ctx)==0&&ctx!=IntPtr.Zero){
    amd=true;int n=0;ADL2_Adapter_NumberOfAdapters_Get(ctx,ref n);
    if(n>0&&n<256){
     var p=Marshal.AllocHGlobal(n*InfoSize);
     try{
      for(int i=0;i<n*InfoSize;i++)Marshal.WriteByte(p,i,0);
      if(ADL2_Adapter_AdapterInfo_Get(ctx,p,n*InfoSize)==0){
       var seen=new HashSet<string>();
       for(int i=0;i<n;i++){
        var at=IntPtr.Add(p,i*InfoSize);int id=Marshal.ReadInt32(at,4);string bus=Marshal.ReadInt32(at,BusAt)+"."+Marshal.ReadInt32(at,BusAt+4);
        if(!seen.Contains(bus)){string name=Marshal.PtrToStringAnsi(IntPtr.Add(at,NameAt));if(!string.IsNullOrWhiteSpace(name)&&ReadAmd(id,name).Temp>0){seen.Add(bus);cards.Add(new KeyValuePair<int,string>(id,name.Trim()));}}
       }
      }
     }finally{Marshal.FreeHGlobal(p);}
    }
   }
  }catch(DllNotFoundException){}catch(EntryPointNotFoundException){why="Driver de vídeo antigo.";}catch(BadImageFormatException){}
  // Drivers antigos da NVIDIA deixam a biblioteca em outra pasta. Carregada uma vez, o nome passa a valer.
  try{string side=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"NVIDIA Corporation\NVSMI\nvml.dll");if(!File.Exists(Path.Combine(Environment.SystemDirectory,Nv))&&File.Exists(side))LoadLibraryW(side);nv=nvmlInit_v2()==0;}catch(DllNotFoundException){}catch(EntryPointNotFoundException){}catch(BadImageFormatException){}
  if(!amd&&!nv&&why=="")why=SystemData.Gpus().Length>0&&SystemData.Gpus().All(x=>x.ToUpperInvariant().Contains("INTEL"))?"O Vértice ainda não lê a temperatura de vídeo Intel.":"O driver da placa de vídeo não oferece leitura. Instale ou atualize o driver do fabricante.";
 }
 // Cada entrada do PMLog traz "suportado" e "valor". Zero sem suporte nunca vira leitura.
 public static double Pick(int[] log,int id)=>log!=null&&1+id*2+1<log.Length&&log[1+id*2]!=0?log[1+id*2+1]:-1;
 public static double Celsius(double v)=>v>0&&v<=125?v:-1;
 static double Safe(Func<double> read){try{return read();}catch(EntryPointNotFoundException){return -1;}}
 Card ReadAmd(int i,string name){
  var c=new Card{Name=name};
  Safe(()=>{
   int size=4+Sensors*8;var p=Marshal.AllocHGlobal(size);
   try{
    for(int k=0;k<size;k++)Marshal.WriteByte(p,k,0);Marshal.WriteInt32(p,0,size);
    if(ADL2_New_QueryPMLogData_Get(ctx,i,p)!=0)return 0;
    var log=new int[size/4];Marshal.Copy(p,log,0,log.Length);
    c.Temp=Celsius(Pick(log,8));if(c.Temp<0)c.Temp=Celsius(Pick(log,28));c.Hot=Celsius(Pick(log,27));c.Load=Pick(log,19);c.Clock=Pick(log,1);c.Mem=Pick(log,2);c.Rpm=Pick(log,14);c.Fan=Pick(log,15);c.Power=Pick(log,23);
   }finally{Marshal.FreeHGlobal(p);}return 0;
  });
  if(c.Temp<0)c.Temp=Safe(()=>{int t=0;return ADL2_OverdriveN_Temperature_Get(ctx,i,1,ref t)==0?Celsius(t/1000d):-1;});
  if(c.Temp<0)c.Temp=Safe(()=>{var t=new[]{8,0};return ADL2_Overdrive5_Temperature_Get(ctx,i,0,t)==0?Celsius(t[1]/1000d):-1;});
  if(c.Temp<0)return c;
  if(c.Load<0||c.Clock<0)Safe(()=>{var s=new int[24];if(ADL2_OverdriveN_PerformanceStatus_Get(ctx,i,s)==0){if(c.Clock<0&&s[0]>0)c.Clock=s[0]/100d;if(c.Mem<0&&s[1]>0)c.Mem=s[1]/100d;if(c.Load<0&&s[6]>=0&&s[6]<=100)c.Load=s[6];}return 0;});
  // ADLFanSpeedValue: tamanho, tipo (1 %, 2 rpm), valor, sinalizadores.
  if(c.Fan<0)c.Fan=Safe(()=>{var f=new[]{16,1,0,0};return ADL2_Overdrive5_FanSpeed_Get(ctx,i,0,f)==0&&f[2]>=0&&f[2]<=100?f[2]:-1;});
  if(c.Rpm<0)c.Rpm=Safe(()=>{var f=new[]{16,2,0,0};return ADL2_Overdrive5_FanSpeed_Get(ctx,i,0,f)==0&&f[2]>=0&&f[2]<20000?f[2]:-1;});
  if(c.Power<=0)c.Power=Safe(()=>{int w=0;return ADL2_Overdrive6_CurrentPower_Get(ctx,i,0,ref w)==0&&w>0?w/256d:-1;});
  c.Used=Safe(()=>{int mb;return ADL2_Adapter_DedicatedVRAMUsage_Get(ctx,i,out mb)==0&&mb>=0?mb/1024d:-1;});
  return c;
 }
 static Card ReadNv(uint i){
  IntPtr d;if(nvmlDeviceGetHandleByIndex_v2(i,out d)!=0)return null;
  var c=new Card();var b=new byte[96];c.Name=nvmlDeviceGetName(d,b,96)==0?Encoding.ASCII.GetString(b).TrimEnd('\0'):"NVIDIA";uint v;
  if(nvmlDeviceGetTemperature(d,0,out v)==0)c.Temp=Celsius(v);var u=new uint[2];if(nvmlDeviceGetUtilizationRates(d,u)==0)c.Load=u[0];
  if(nvmlDeviceGetFanSpeed(d,out v)==0)c.Fan=v;if(nvmlDeviceGetPowerUsage(d,out v)==0)c.Power=v/1000d;if(nvmlDeviceGetClockInfo(d,0,out v)==0)c.Clock=v;if(nvmlDeviceGetClockInfo(d,2,out v)==0)c.Mem=v;
  var m=new ulong[3];if(nvmlDeviceGetMemoryInfo(d,m)==0){c.Total=m[0]/1073741824d;c.Used=m[2]/1073741824d;}return c;
 }
 public Card[] Read(){
  lock(gate){
   var r=new List<Card>();if(closed)return r.ToArray();
   if(amd)foreach(var x in cards)try{r.Add(ReadAmd(x.Key,x.Value));}catch{}
   if(nv)for(uint i=0;i<4;i++)try{var c=ReadNv(i);if(c==null)break;r.Add(c);}catch{break;}
   return r.OrderBy(x=>SystemData.GpuRank(x.Name)).ToArray();
  }
 }
 public void Dispose(){lock(gate){if(closed)return;closed=true;try{if(amd)ADL2_Main_Control_Destroy(ctx);}catch{}try{if(nv)nvmlShutdown();}catch{}}}
}

// Processador: só existe leitura em nível de kernel. O PawnIO é um driver assinado e opcional; o Vértice só lê.
// Módulos oficiais namazso/PawnIO.Modules 0.2.11 (LGPL-2.1), sem modificação.
sealed class CpuSense:IDisposable{
 const uint Load=(41394u<<16)|(0x821u<<2),Call=(41394u<<16)|(0x841u<<2);const int NameLength=32;const long Thermal=0x59800;
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFileW(string path,uint access,uint share,IntPtr sa,uint mode,uint attrs,IntPtr template);
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool DeviceIoControl(Microsoft.Win32.SafeHandles.SafeFileHandle h,uint code,byte[] input,int length,[Out]byte[] output,int size,out int count,IntPtr unused);
 readonly Microsoft.Win32.SafeHandles.SafeFileHandle device;readonly bool amd;readonly string model;double limit=100;
 public readonly string Error="";
 public static bool Installed{get{foreach(var v in new[]{RegistryView.Registry64,RegistryView.Registry32})try{using(var b=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,v))using(var k=b.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO"))if(k!=null)return true;}catch{}return false;}}
 static string Info(string name){try{using(var k=Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))return Convert.ToString(k?.GetValue(name));}catch{return "";}}
 public static byte[] Unpack(string s){using(var z=new System.IO.Compression.DeflateStream(new MemoryStream(Convert.FromBase64String(s)),System.IO.Compression.CompressionMode.Decompress))using(var m=new MemoryStream()){z.CopyTo(m);return m.ToArray();}}
 public CpuSense(){
  model=Info("ProcessorNameString");string maker=Info("VendorIdentifier"),id=Info("Identifier");amd=maker=="AuthenticAMD";
  var family=System.Text.RegularExpressions.Regex.Match(id,@"Family (\d+)");
  if(amd&&(!family.Success||int.Parse(family.Groups[1].Value,CultureInfo.InvariantCulture)<23)||!amd&&maker!="GenuineIntel"){Error="Este processador não tem leitura no Vértice.";return;}
  device=CreateFileW(@"\\?\GLOBALROOT\Device\PawnIO",0xC0000000,3,IntPtr.Zero,3,128,IntPtr.Zero);
  if(device.IsInvalid){Error=Marshal.GetLastWin32Error()==5?"O Windows negou acesso ao PawnIO.":"O PawnIO não respondeu. Reinicie o PC depois de instalar.";return;}
  var code=Unpack(amd?Amd:Intel);int n;if(!DeviceIoControl(device,Load,code,code.Length,null,0,out n,IntPtr.Zero)){Error="O PawnIO recusou o módulo de leitura. Atualize o PawnIO.";device.Dispose();return;}
  if(!amd){long t;if(Run("ioctl_read_msr",0x1A2,out t)&&(t>>16&0xFF)>0)limit=t>>16&0xFF;}
 }
 bool Run(string name,long arg,out long value){
  value=0;var q=new byte[NameLength+8];Encoding.ASCII.GetBytes(name,0,name.Length,q,0);BitConverter.GetBytes(arg).CopyTo(q,NameLength);
  var r=new byte[8];int n;if(!DeviceIoControl(device,Call,q,q.Length,r,r.Length,out n,IntPtr.Zero)||n<8)return false;value=BitConverter.ToInt64(r,0);return true;
 }
 public static double Ryzen(uint raw,string name){
  double t=(raw>>21)*.125;if((raw&0x80000)!=0||(raw&0x30000)==0x30000)t-=49;
  name=name??"";if(name.Contains("1600X")||name.Contains("1700X")||name.Contains("1800X"))t-=20;else if(name.Contains("2700X"))t-=10;else if(name.Contains("Threadripper 19")||name.Contains("Threadripper 29"))t-=27;
  return t>0&&t<=125?t:-1;
 }
 public static double Core(long raw,double limit){if((raw&0x80000000)==0)return -1;double t=limit-(raw>>16&0x7F);return t>0&&t<=125?t:-1;}
 public double Read(){
  if(Error!="")return -1;long v;
  if(!amd)return Run("ioctl_read_msr",0x1B1,out v)||Run("ioctl_read_msr",0x19C,out v)?Core(v,limit):-1;
  // O barramento PCI é compartilhado com outros monitores. O mutex é o mesmo usado por eles.
  bool mine=false;
  using(var m=new System.Threading.Mutex(false,@"Global\Access_PCI")){
   try{try{mine=m.WaitOne(200);}catch(System.Threading.AbandonedMutexException){mine=true;}return mine&&Run("ioctl_read_smn",Thermal,out v)?Ryzen((uint)v,model):-1;}
   finally{if(mine)m.ReleaseMutex();}
  }
 }
 public void Dispose(){device?.Dispose();}
 const string Amd="7VoLTJNXFL4txYKoVEUsDJWHSDNBcNOJzLkxlYGIMiNY4yZgebTiAxEjanxtPoiK6BBhvsY2nbg4H4xkOBkhxjmic5oB2vmckWmJbhZGsm4qHdJzDD1y/dta3CM2aU6/+997zz33fOfec+9fJmZsebiXLvmQ4+qgqsY5U6cMUjsHzWS9LjR1j051n98UNDG+LKImZZLMtSBOU7BgY9fGASPCKkcvj9b10Y5VLp4+TXrtx6aXGybs3ph4ZfR1w/LeNXeaTykNGfEHb/mud0yoDc//LKghPu6XA2emzS+avnn0leLCiyV+rr0GBWtrQ7q4vXZkpVvAtcXpw2/uSolfdynRY1RA/6y8vE8u1Q48778qO3XVMM+CRP/bN2om7k74o+KnNVcdK27vZJIV4dF3RTUjt06cG5Leq+Zo7PJNooyYqb9+HJy/46THrnuS35RG+QsNaQ0Xxg7Rbs1vNBaWbinNffdu3br3wl+KLSxZWvBWYeGIJfVHD/6+dkx2v7Iz0mlD/8obOKNrTKny7KoJqe6T96pObKmKj9y2bff6ZSNz98YVSz3OKsLOLZtUObmo95pwXfj+ysOXVtx9O9c9bvDwWR7VM4zSY+ID0e/39H71vPOFyqX++4e8HnhfvaH2xJ0dzdKLivUlEZlNFarivJPfRP+w55T7+p5lSQ3Nen3isHc8Yj+tXzVyvO/lmrB045VDyxQ+Q7/qZ/Q8eK720rX8fWPOb2tM+GJK4dcq2Z5G7ekbukqfyxHVmydEbdhS92L38S5pMWG1gePq/8yNrdOGrBiuv1of/LmD38HjW78fV9zDt0HrJUoKa/5OvmR70uhixcwbed9GTq/LKZh076O8M8oo7f7yqYviiwIYu97o4sKYE5OLGFs5iLGHZUX7GCv2YWwUY2xK63djB99zvRnb1Cq1noztapXZfRk7wEyfCpDHQZ4GWQfyNkixyCRdWuUAppmnypqdkJmSlJwwZ0Fme7hgzlyAizI1WSltj1UZCzXJrPVXW5W2H20PWYZKk6CaNzdVk2ZqnLxoXmZy+1JTH6bitJSshKRMlZolp8xcmJaQkamZm8XYGGb+6Q8yCqQDSG+Q7qRcDrIrSCPIISA9QYaA7EH64+lREOkuUM+J6Au0sJ3UxnaONraT2NhOxGknIfUDCba3P7G+M0gZKfcBWfXA2PYR6h/9NshOeiNBr93sN9o2js0tltkv49lvo155y5Pt9wL5s6ma0ZnEfzfy/E1OvLqQenIyPsYZN69cTsrHkfpenHFge38/39X1O5tOu3PGR/kWSOLf0vktJ7zm6ZE/pZ5YC/XInlKP7r6pPzq//1b+iOzMHyw3wDjouKQkLhnTu7aPSyx3I3HM89tj/bmaxznlaQBn3cd9VAv92m6Pa4f6u9loj551bI+EY08wsefcU9rjSvRjv9WkXwcyfwpOnDiQcfHyDbSjD2mHeoOJPaEW7tMW7xfEbmv7deqkflsbVD0UIwH6gVQL7bt+pnYjSLsQznrgS8ZH1xFsr3d4cvzTdj3Ic7p+GTjr12KRZevwOGKHF5kPBbGrK8EBj8Wz6YPzPRDkG5x9k66PThauk87EvxIy7iASD9T+wWR+9Zz4xHIajwayD/LOHX3IfPhZOR8ygfOKXGD9icB8kKNPJKAPea0Q2TZebK8DOZ6s7+Uwj9iPGjCOSwlYjPk1YLQ/FDD6XwEYz0dywF2QX4CRZ4YWcz7pWsz9qgX8aB0HjPNc3mKev8gE/IT+yBDwB52/HPGT55/WV4rN59uP7AcbsF/AuF5kA14iMvfHUpG5P24xU9yhP3SAQx/5U1TV3h8SwOiPPoDRH0mA0R8qwOiPZMDojxTA6I9UwOiPNMAlgNWAiwBrAOcAngU4G3A6YDXg+YCVgD8Qm3Ak4HzAoYC3AVYA/hAwno+2A3YCvAOwAfLuw4B1gI8A1gIuBVwN+EvAeD4oA1yC51EZ2A/YB3AOYF/A2YAHA1Y/MF8Xebzr30m8LxJZx3u1yJz3boT3yMscwstswkvkPfIOeY+8Q94j75D3aYT3asJ7DeH9LML7dMJ75JmW8Ap5j7xA3iMPkPfIA+Q98gB5jzxA3iMPkPfIA+S9tTyg/uXlXzS/wPrD7ZR/YR5SbeW4Qp7RuEI4z3ntRRz9dN67t67L7e9jePkUjVfpY/dBpj16iEBeSvMjmn86ce4BQptN9YXyRV+wx+Z8USDv45339CTPFrLT2jwbx6MTyEMlJC/n5RvYD9Vj7zgVP6M4ZVbGKXsep50Sp96Gzo1TofsB3j2jrfEoFohHoXMh79zzfB/8b8aXpfcvvH3CYKf3EdaWKzj8diDjDbGS3511/2NpHEUJ3bsYO77v9ZV1zE/eenWMrFeW3rvw3nck/kP+lvzP/K0g8432Jz+PJ7vMr637GOPMjyPnPtfSfYMXl94WjuPR++/r5utEl/fXJjVGNFQ9rV6h/eKx/wPcML8/FNpHbM3LIm+a69F3kp5QokfHeS+hI/sg7xxF509u4XvVLgLvVSm/kQd9Qb5C4kkt0M6TvDezV75i6X4kF/j/AePksVg/HGQMyLHkXi4J5ByQGpCz8X0SyKEg8b1YGNGTamV/tL0/yGxSjv3MI+t/CulXqD+6rv4N";
 const string Intel="7Zd7TJNXFMAvr1Jgmo4RVgfyZmOGQMcGFHFYQLAKJCwbokxlhPIyvIQyXvL2gRMV1E02QEWBuDkSZAzJlE2IYhFBCPGxBVSGgwohIEuwNGCH7bnJuPOupVb/8ku+nP7ud+553O+c794ibYRSt3ddDf57q6xt0O0Ip6tJVLPy7oAwLKGzqc1vYm8Od1gvu+/xcMGhX5OLTrXGx5SXFY44mfUc+3aT3ceCEKG5894eZ9+HBUlbWqWsAt8E3pNcyZeHsrmWkijRo9TYxN7A4ZGLbrLDLnOd7Wa9xwv6CkNk0prf93yeJZv9Irhw4njtUFt0jtnOHbfWlQnqehiF0fUcU/+f9+2ayavP27euwzs97Vykt8yo0cF17q94Hvu8054qYdS03k/Ffva3xcZVm3IandfEVA168U8zI36xtmvIOBl3IPvO2sDb8W4NVanGhkmRd6Rbt7Q1tFYLToy5eFRsa05zsdSTZfCN4+qZQ+2O0d+cydx2Q4eV7+i3wtN23DCw4vA96WRWhzu3JP/r3o7+/dyrHjX541dKQsMCLmXmernHeDVZHIy/1t/DXslsDr+kE7oxfezap6NlM2GcoCcpLmvPnAu/yfjIP9Rnpmf+s9BKrrihu9eVX/RVZ03XjVpG0+ruhiKT9fcz/UvnPwj4IS3MjBU9u9OTf/3PrPsXvp+Lnty3/J7oVOeuBKsQaXqcvaBi5I+6etvqbp1HB5rGSgN4uf1BZx9cGDKuDW18j31s0n33xPzb412DP05/Nz7wSfPJtg2CibYdrRH50r60VRPViQZVowO/jRfW7jdJ9DFwKMmzaeeemL11U+Tk0Do18CHvyrzk/e0iY4SGHhsZIcREDQihZyy/jyA0xUJozcJY4MId/5zbyhChxGdzliGUgxTXQZBHQVaCrFu4LVFcUqQwPjwlKkIQnpCaApieEieMknNkclqcAC38kqvIf8gfopgoYXhESmQsQr5o8WUBcgNIHZBWIE2JcTZIQ5AykE4g3wHJAbmcsEfz40BIUyV6TMKfo4rz9NWcp6fmPF0152lR5ukS+o4Ea/p9Yn0DkCxi3Brk5XmZ/FJmH7+3dzXklw9+NZa/TL04Sp+qlj+Llr+aftlP/z9/c5APFGoyA6L/3yCe+1D61YjQYxPxIUrctHE2Me5H6JtT4sDz7W1tdj+snO4ypcRH1psj0f+qrm8LUdc0P+wX9BOsoh/WC/oRzynskeurrH9wfv4gkynvRYuwZwMyVvv5+oiizwX9jUT8IliPVcDFwD3AGcCj2C+wGHgzcDAEygcuB+YCVwI7AJ8GZgPXADOB64El0I/ngcXAWgwF3wVmAIuA9YFbgJnAZ4FZwOXAbwIXA78FnAFsAhwLzAbeDLwCmA9sBswFNgd2wN8XxuLvjTUwE5gLLIE69gAWA6/G+QN74vyBeYzF/eaN8wf2wfkDB+H8gZXV1cuq6xa0tLouRovrmkHUNa7LYqLOcF3jOsJ1jesG1zWuG1zXuG5wXS91ncj8bXFfUfZXQ0LflZjHodi1IeyQ8dnhdVpiXJxXFBeH8pw2X4vin1z3hb8Gl/+9v5P7ugTeK1nP+v85XyhOGE7EuVxC1IUOMU7uK0zKvtI7q9DH68Gj5GMD+ZgT9pTlR64rjn+KiJ+cZ0TosVXMk0U5n2gRfthEPGLKemL/usQ5n0X5LmE7pB9N96n2K+pTtMQ+Ra/79KX0KdJwnyr7n0c7p6rbf9qU/qPFaaFkfybt61Dsqbp/kH4uUuqCFgd+T7zpxef+uqPd12eS1y/TtF/8/B8=";
}

// Ajudante com permissão: lê o processador e os discos enquanto o Vértice estiver aberto e publica no Registro.
static class SenseHost{
 public const string Key=Ry.Base+@"\Sensores";const int Every=1000;
 public static int Run(string[] a){
  int parent;if(!Ry.IsAdmin)return 5;
  if(a.Length!=3||!System.Text.RegularExpressions.Regex.IsMatch(a[1],"^[0-9a-f]{32}$")||!int.TryParse(a[2],out parent))return 2;
  using(var k=Registry.LocalMachine.CreateSubKey(Key,RegistryKeyPermissionCheck.ReadWriteSubTree,RegistryOptions.Volatile))
  using(var owner=Process.GetProcessById(parent))using(var cpu=new CpuSense()){
   int turn=0;
   do{
    string disks=turn++%30==0?string.Join("\n",DiskSense.Counters().Select(x=>x.Key+"="+x.Value)):null;
    k.SetValue("Cpu",a[1]+"|"+cpu.Read().ToString("0.0",CultureInfo.InvariantCulture)+"|"+cpu.Error+"|"+DateTime.UtcNow.Ticks);
    if(disks!=null)k.SetValue("Discos",a[1]+"|"+disks);
   }while(!owner.WaitForExit(Every));
  }return 0;
 }
 public static double Hear(string token,out string error){
  error="";
  try{using(var k=Registry.LocalMachine.OpenSubKey(Key)){var s=(k?.GetValue("Cpu") as string??"").Split('|');if(s.Length!=4||s[0]!=token||DateTime.UtcNow.Ticks-long.Parse(s[3],CultureInfo.InvariantCulture)>TimeSpan.TicksPerSecond*6)return -2;error=s[2];return double.Parse(s[1],NumberStyles.Float,CultureInfo.InvariantCulture);}}catch{return -2;}
 }
 public static Dictionary<string,int> Disks(string token){
  var d=new Dictionary<string,int>();
  try{using(var k=Registry.LocalMachine.OpenSubKey(Key)){var s=k?.GetValue("Discos") as string??"";if(s.StartsWith(token+"|"))foreach(var l in s.Substring(33).Split('\n')){var p=l.Split('=');int t;if(p.Length==2&&int.TryParse(p[1],out t))d[p[0]]=t;}}}catch{}return d;
 }
}

static class DiskSense{
 public sealed class Disk{public string Id="",Name="",Kind="";public double Size=-1;public int Health=-1,Temp=-1;}
 const string Space=@"root\Microsoft\Windows\Storage";
 public static Dictionary<string,int> Counters(){
  var r=new Dictionary<string,int>();Health.Query(Space,"SELECT DeviceId, Temperature FROM MSFT_StorageReliabilityCounter",x=>{int t;if(int.TryParse(Convert.ToString(x["Temperature"]),out t)&&t>0&&t<=125)r[Convert.ToString(x["DeviceId"])]=t;});return r;
 }
 public static Disk[] Read(){
  var list=new List<Disk>();
  Health.Query(Space,"SELECT FriendlyName, DeviceId, HealthStatus, Size, MediaType, BusType FROM MSFT_PhysicalDisk",x=>{
   int h,m,b,n;var d=new Disk{Id=Convert.ToString(x["DeviceId"]),Name=Convert.ToString(x["FriendlyName"])};if(int.TryParse(Convert.ToString(x["HealthStatus"]),out h))d.Health=h;
   if(x["Size"]!=null)d.Size=Convert.ToDouble(x["Size"])/1e9;int.TryParse(Convert.ToString(x["MediaType"]),out m);int.TryParse(Convert.ToString(x["BusType"]),out b);d.Kind=b==17?"SSD NVMe":m==4?"SSD":m==3?"HD":b==7?"USB":"Disco";
   if(int.TryParse(d.Id,out n)){var t=Thermal.Of(n);if(t!=null)d.Temp=t.Value;}
   list.Add(d);
  });return list.OrderBy(x=>x.Id).ToArray();
 }
}

// ---------- 2.5 • peças da interface ----------
sealed class Flip:Button{
 readonly Border track,knob;readonly TranslateTransform slide=new TranslateTransform();bool on;string tone;
 const double Travel=18;
 public Flip(string name,bool value,string color="43C6FF"){
  tone=color;knob=new Border{Width=14,Height=14,CornerRadius=new CornerRadius(7),HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(4,0,0,0),RenderTransform=slide};
  track=new Border{Width=42,Height=22,CornerRadius=new CornerRadius(11),BorderThickness=new Thickness(1.2),Child=knob};
  var f=new FrameworkElementFactory(typeof(Border));f.SetValue(Border.CornerRadiusProperty,new CornerRadius(13));f.SetValue(Border.PaddingProperty,new Thickness(3));f.SetValue(Border.BorderThicknessProperty,new Thickness(1.5));f.SetValue(Border.BorderBrushProperty,Brushes.Transparent);f.SetValue(Border.BackgroundProperty,Brushes.Transparent);f.Name="Ring";
  f.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));var t=new ControlTemplate(typeof(Button)){VisualTree=f};
  var focus=new Trigger{Property=IsKeyboardFocusedProperty,Value=true};focus.Setters.Add(new Setter(Border.BorderBrushProperty,Brand.B("43DDFF"),"Ring"));t.Triggers.Add(focus);
  Template=t;FocusVisualStyle=null;Cursor=Cursors.Hand;Content=track;VerticalAlignment=VerticalAlignment.Center;
  System.Windows.Automation.AutomationProperties.SetName(this,name);on=value;slide.X=on?Travel:0;Paint();
  MouseEnter+=(s,e)=>{if(!on)track.BorderBrush=Brand.B("7FA0CC");};MouseLeave+=(s,e)=>Paint();
  IsEnabledChanged+=(s,e)=>Opacity=IsEnabled?1:.4;
 }
 void Paint(){track.Background=on?Brand.B(tone):Brand.B("111C2E");track.BorderBrush=on?Brand.B(tone):Brand.B("4A6288");knob.Background=on?Brand.B("041225"):Brand.B("9DB3D2");}
 public void Set(bool value,string color){
  bool moved=value!=on;on=value;tone=color;Paint();System.Windows.Automation.AutomationProperties.SetHelpText(this,on?"ligado":"desligado");
  if(moved)slide.BeginAnimation(TranslateTransform.XProperty,new System.Windows.Media.Animation.DoubleAnimation(on?Travel:0,TimeSpan.FromMilliseconds(150)){EasingFunction=new System.Windows.Media.Animation.QuarticEase{EasingMode=System.Windows.Media.Animation.EasingMode.EaseOut}});
 }
}
// Gráfico de área. Valores negativos são falhas e aparecem como traço vermelho.
sealed class Area:FrameworkElement{
 double[] data=new double[0];double top;readonly string color;readonly int slots;readonly bool marks;
 public Area(string tone,int width=60,bool lost=false){color=tone;slots=width;marks=lost;ClipToBounds=true;IsHitTestVisible=false;}
 public void Show(IEnumerable<double> values,double max){data=values.ToArray();top=max;InvalidateVisual();}
 protected override void OnRender(DrawingContext dc){
  double w=ActualWidth,h=ActualHeight;if(w<2||h<2)return;
  dc.DrawLine(new Pen(Brand.B("22324C"),1),new Point(0,h-.5),new Point(w,h-.5));if(data.Length==0||top<=0)return;
  int n=Math.Max(slots,data.Length);double X(int i)=>w*(n-data.Length+i)/Math.Max(1,n-1);double Y(double v)=>h-2-(h-6)*Math.Min(1,Math.Max(0,v)/top);
  var line=new StreamGeometry();var fill=new StreamGeometry();
  using(var l=line.Open())using(var f=fill.Open()){
   bool open=false;double last=0;
   for(int i=0;i<data.Length;i++){
    if(data[i]<0){if(open){f.LineTo(new Point(last,h),false,false);open=false;}if(marks&&data[i]==-1)dc.DrawLine(new Pen(Brand.B("FF6B7A"),2),new Point(X(i),h-2),new Point(X(i),h*.35));continue;}
    var p=new Point(X(i),Y(data[i]));if(!open){l.BeginFigure(p,false,false);f.BeginFigure(new Point(p.X,h),true,true);f.LineTo(p,false,false);open=true;}else{l.LineTo(p,true,true);f.LineTo(p,false,false);}last=p.X;
   }
   if(open)f.LineTo(new Point(last,h),false,false);
  }
  line.Freeze();fill.Freeze();var c=Brand.B(color).Color;var g=new LinearGradientBrush(Color.FromArgb(82,c.R,c.G,c.B),Color.FromArgb(6,c.R,c.G,c.B),90);
  dc.DrawGeometry(g,null,fill);dc.DrawGeometry(null,new Pen(Brand.B(color),1.8){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},line);
 }
}
sealed class Ring:FrameworkElement{
 double value=-1;readonly string color;readonly double weight;
 public Ring(string tone,double thick=8){color=tone;weight=thick;IsHitTestVisible=false;}
 public void Show(double v){value=v;InvalidateVisual();}
 protected override void OnRender(DrawingContext dc){
  double r=Math.Min(ActualWidth,ActualHeight)/2-weight/2;if(r<4)return;var c=new Point(ActualWidth/2,ActualHeight/2);
  dc.DrawEllipse(null,new Pen(Brand.B("1E2E48"),weight),c,r,r);if(value<=0)return;
  double a=Math.Min(.9999,value)*2*Math.PI;var g=new StreamGeometry();using(var x=g.Open()){x.BeginFigure(new Point(c.X,c.Y-r),false,false);x.ArcTo(new Point(c.X+r*Math.Sin(a),c.Y-r*Math.Cos(a)),new Size(r,r),0,a>Math.PI,SweepDirection.Clockwise,true,false);}
  g.Freeze();dc.DrawGeometry(null,new Pen(Brand.B(color),weight){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},g);
 }
}
// Cada ponto é uma medição; a caixa vai do percentil 25 ao 75 e o traço claro marca o 90.
sealed class Strip25:FrameworkElement{
 readonly double[] v;readonly double max;readonly string color;
 public Strip25(double[] values,double top,string tone){v=values;max=top;color=tone;Height=26;IsHitTestVisible=false;}
 protected override void OnRender(DrawingContext dc){
  double w=ActualWidth-10,y=ActualHeight/2;if(w<10)return;double X(double a)=>5+w*Math.Min(1,a/Math.Max(.001,max));
  dc.DrawLine(new Pen(Brand.B("22324C"),1),new Point(5,y),new Point(5+w,y));if(v.Length==0)return;var c=Brand.B(color).Color;
  double a1=X(SpeedRun.Percentile(v,.25)),a2=X(SpeedRun.Percentile(v,.75));dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(56,c.R,c.G,c.B)),null,new Rect(a1,y-8,Math.Max(3,a2-a1),16),3,3);
  foreach(var a in v)dc.DrawEllipse(Brand.B(color),null,new Point(X(a),y),2.6,2.6);
  double p=X(SpeedRun.Percentile(v,.9));dc.DrawLine(new Pen(Brand.B("F0F6FF"),2),new Point(p,y-9),new Point(p,y+9));
 }
}

partial class Shell{
 const string SideBack="0A1120",Raise="16243A",Danger="FF8D97";
 static TextBlock Num(string s,double size,string color=White){var t=Txt(s,size,color,true);t.TextWrapping=TextWrapping.NoWrap;System.Windows.Documents.Typography.SetNumeralAlignment(t,FontNumeralAlignment.Tabular);return t;}
 static TextBlock Cap(string s)=>Txt(s,12.5,Soft);
 static TextBlock H(string s)=>Txt(s,15.5,White,true);
 static Border Chip(string s,string color){var t=Txt(s,11.5,color,true);t.TextWrapping=TextWrapping.NoWrap;var c=B(color).Color;return new Border{Child=t,Background=new SolidColorBrush(Color.FromArgb(30,c.R,c.G,c.B)),CornerRadius=new CornerRadius(6),Padding=M(8,3,8,3),VerticalAlignment=VerticalAlignment.Center};}
 static Border Switches(string[] labels,int activeTab,Action<int> select){
  var row=new WrapPanel();
  for(int j=0;j<labels.Length;j++){
   int k=j;var b=Btn(Txt(labels[k],13.5,activeTab==k?White:Soft,true),()=>select(k),activeTab==k?"22406B":"Transparent",7,13.5);b.Padding=M(14,7,14,7);row.Children.Add(b);
  }
  return new Border{Child=row,Background=B("0B1424"),BorderBrush=B(Line),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(9),Padding=new Thickness(3),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center};
 }
 void Say(string text,string color=Blue,double top=0){if(!string.IsNullOrEmpty(text)){var p=new DockPanel();var i=Sym("info",color,17);i.VerticalAlignment=VerticalAlignment.Top;i.Margin=M(0,2,11);p.Children.Add(i);p.Children.Add(Txt(text,13.5,White));Add(Box(p,"10233A",13,10),top);}}
 static Grid Split(double left,double right,FrameworkElement a,FrameworkElement b){var g=Columns(a,b);g.ColumnDefinitions[0].Width=new GridLength(left,GridUnitType.Star);g.ColumnDefinitions[2].Width=new GridLength(right,GridUnitType.Star);return g;}
 static TextBox Find(string hint,string value,Action<string> changed,out FrameworkElement view){
  var f=Field();f.Text=value;f.BorderThickness=new Thickness(0);f.Background=Brushes.Transparent;f.Padding=M(0,8,6,8);f.VerticalContentAlignment=VerticalAlignment.Center;f.FontSize=13.5;
  var ghost=Txt(hint,13.5,"8499B8");ghost.IsHitTestVisible=false;ghost.Margin=M(3);ghost.TextWrapping=TextWrapping.NoWrap;ghost.Visibility=value==""?Visibility.Visible:Visibility.Collapsed;
  var g=new Grid();g.Children.Add(f);g.Children.Add(ghost);var d=new DockPanel();d.Children.Add(Gap(Sym("search",Soft,15),0,8,0,11));d.Children.Add(g);
  var box=new Border{Child=d,Background=B("0B1424"),BorderBrush=B(Line),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(9)};
  f.GotKeyboardFocus+=(s,e)=>box.BorderBrush=B(Blue);f.LostKeyboardFocus+=(s,e)=>box.BorderBrush=B(Line);
  f.TextChanged+=(s,e)=>{ghost.Visibility=f.Text==""?Visibility.Visible:Visibility.Collapsed;changed(f.Text);};view=box;return f;
 }

 // ---------- navegação ----------
 sealed class Place{public string Key,Label,Icon,Group;public Place(string group,string key,string icon,string label=null){Group=group;Key=key;Icon=icon;Label=label??key;}}
 static readonly Place[] Map={
  new Place("","Início","house"),new Place("","Otimizar","sliders-horizontal"),new Place("","Privacidade","fingerprint-pattern"),new Place("","Rede","network"),new Place("","Hardware","cpu"),
  new Place("Windows","Inicialização","power"),new Place("Windows","Processos","activity"),new Place("Windows","Serviços","server"),new Place("Windows","Recursos","layers"),new Place("Windows","Políticas","list-checks"),
  new Place("Programas",InstallPage,"package-open","Instalar"),new Place("Programas","Instalados","layout-grid"),new Place("Programas","Debloat","trash-2"),
  new Place("Manutenção","Reparo","wrench"),new Place("Manutenção","Backup","history")};
 readonly string[] pages=Map.Select(x=>x.Key).Concat(new[]{"Novidades","Configurações"}).ToArray();
 readonly StackPanel side=new StackPanel();readonly Dictionary<string,Button> sideButtons=new Dictionary<string,Button>();
 ColumnDefinition sideColumn;Border brandBox;TextBox finder;StackPanel headActions;bool tight;string cameFrom="Início";
 const double SideWide=212,SideTight=62;
 static string Subtitle(string key){
  switch(key){
   case "Otimizar":return "Ligue o que quiser e aplique de uma vez. Cada valor anterior fica guardado.";
   case "Privacidade":return "O que o Windows coleta, sugere e compartilha.";
   case "Rede":return "Velocidade, estabilidade, DNS e ajustes da conexão.";
   case "Hardware":return "Temperaturas e uso ao vivo.";
   case "Inicialização":return "O que abre junto com o Windows.";
   case "Processos":return "O que está usando o processador e a memória agora.";
   case "Serviços":return "Programas de fundo do Windows e como eles iniciam.";
   case "Recursos":return "Partes do Windows que você pode desligar.";
   case "Políticas":return "Regras que travam opções do Windows neste PC.";
   case InstallPage:return "Seus programas depois de formatar, em uma fila só.";
   case "Instalados":return "Programas registrados no Windows.";
   case "Debloat":return "Remova o que veio junto e libere espaço.";
   case "Reparo":return "Verificações e consertos do próprio Windows.";
   case "Backup":return "Seus ajustes, o navegador e os saves dos jogos.";
   case "Novidades":return "O que mudou em cada versão do Vértice.";
   default:return "";
  }
 }
 static string LabelOf(string key)=>key==InstallPage?"Instalar programas":key=="Início"?"Seu PC":key=="Busca"?"Resultados":key=="Reparo"?"Reparo e proteção":key=="Debloat"?"Debloat e limpeza":key;
 Button SideButton(Place p){
  var label=Txt(p.Label,14,Soft,true);label.TextWrapping=TextWrapping.NoWrap;
  var b=Btn(Horizontal(Sym(p.Icon,Soft,18),label),()=>{finder.Text="";Go(p.Key);},"Transparent",8,14);
  b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Padding=M(12,7,10,7);b.Margin=M(8,0,8,0);System.Windows.Automation.AutomationProperties.SetName(b,p.Label);b.MouseLeave+=(s,e)=>Highlight();sideButtons[p.Key]=b;return b;
 }
 Button Tool25(string icon,string hint,Action action){
  var g=Sym(icon,Soft,15);g.Margin=new Thickness(0);var b=Btn(g,action,"Transparent",7);b.Width=40;b.Height=32;b.Padding=new Thickness(0);b.ToolTip=hint;b.HorizontalContentAlignment=HorizontalAlignment.Center;System.Windows.Automation.AutomationProperties.SetName(b,hint);return b;
 }
 void CreateTop(Grid grid){
  grid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(50)});grid.RowDefinitions.Add(new RowDefinition());
  sideColumn=new ColumnDefinition{Width=new GridLength(SideWide)};grid.ColumnDefinitions.Add(sideColumn);grid.ColumnDefinitions.Add(new ColumnDefinition());
  var back=new Border{Background=B(SideBack),BorderBrush=B("142036"),BorderThickness=M(0,0,1)};Grid.SetRowSpan(back,2);grid.Children.Add(back);
  MouseButtonEventHandler drag=(s,e)=>{if(e.ChangedButton!=MouseButton.Left)return;if(e.ClickCount==2)Maximize();else if(e.LeftButton==MouseButtonState.Pressed)DragMove();};
  var name=Txt("V É R T I C E",13.5,White,true);name.TextWrapping=TextWrapping.NoWrap;
  brandBox=new Border{Background=Brushes.Transparent,Child=Horizontal(new Image{Source=Brand.Logo(),Width=28,Height=28,Margin=M(16,0,11)},name)};brandBox.MouseLeftButtonDown+=drag;Attach(grid,brandBox,0,0);
  var top=new DockPanel{Background=Brushes.Transparent};top.MouseLeftButtonDown+=drag;
  var controls=Horizontal(Tool25("minus","Minimizar",()=>WindowState=WindowState.Minimized),Tool25("square","Maximizar ou restaurar",Maximize),Tool25("x","Fechar",Close));controls.Margin=M(0,0,8);DockPanel.SetDock(controls,Dock.Right);top.Children.Add(controls);
  FrameworkElement box;finder=Find("Buscar ajuste ou ferramenta   (Ctrl K)","",t=>{if(t.Trim()!=""){if(page!="Busca")cameFrom=page;Go("Busca");}else if(page=="Busca")Go(cameFrom);},out box);
  box.MaxWidth=430;box.Height=34;box.Margin=M(26,8,26,8);box.HorizontalAlignment=HorizontalAlignment.Stretch;top.Children.Add(box);Attach(grid,top,1,0);
  string group="";
  foreach(var p in Map){if(p.Group!=group){group=p.Group;var t=Txt(group,11.5,"7F95B6",true);t.Margin=M(20,10,0,3);t.Tag="group";side.Children.Add(t);}side.Children.Add(SideButton(p));}
  var foot=SideButton(new Place("","Configurações","settings"));foot.Margin=M(8,1,8,10);var news=SideButton(new Place("","Novidades","sparkles"));news.Margin=M(8,6,8,1);
  var bar=new DockPanel();DockPanel.SetDock(foot,Dock.Bottom);bar.Children.Add(foot);DockPanel.SetDock(news,Dock.Bottom);bar.Children.Add(news);bar.Children.Add(new ScrollViewer{Content=side,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false});Attach(grid,bar,0,1);
  body=new StackPanel();scroll=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false};
  var main=new DockPanel();DockPanel.SetDock(fixedActions,Dock.Bottom);main.Children.Add(fixedActions);main.Children.Add(scroll);
  Attach(grid,scene,1,1);Attach(grid,surface,1,1);surface.Children.Add(shade);surface.Children.Add(main);shade.Opacity=0;
  scroll.ScrollChanged+=(s,e)=>shade.Opacity=Math.Min(1,scroll.VerticalOffset/Math.Max(1,scene.Head*.55));Content=grid;
  PreviewKeyDown+=(s,e)=>{
   if(e.Key==Key.K&&Keyboard.Modifiers==ModifierKeys.Control){finder.Focus();finder.SelectAll();e.Handled=true;}
   else if(e.Key==Key.Escape&&finder.Text!=""){finder.Text="";e.Handled=true;}
  };
  MouseMove+=(s,e)=>{if(WindowState==WindowState.Minimized||!IsActive||!scene.Moving)return;var p=e.GetPosition(this);scene.Aim(p.X*2/Math.Max(1,ActualWidth)-1,p.Y*2/Math.Max(1,ActualHeight)-1);};
  MouseLeave+=(s,e)=>scene.Aim(0,0);Deactivated+=(s,e)=>scene.Pause();
  StateChanged+=(s,e)=>{if(WindowState==WindowState.Minimized)scene.Pause();grid.Margin=new Thickness(WindowState==WindowState.Maximized?7:0);};
  SizeChanged+=(s,e)=>Resize(grid,ActualWidth,ActualHeight);
 }
 void Resize(Grid g,double w,double h){
  if(w<1||h<1)return;
  bool slim=w<1000;if(slim!=tight||sideColumn.Width.Value<1){tight=slim;sideColumn.Width=new GridLength(slim?SideTight:SideWide);
   foreach(var x in side.Children.OfType<TextBlock>())x.Visibility=slim?Visibility.Collapsed:Visibility.Visible;
   ((StackPanel)brandBox.Child).Children[1].Visibility=slim?Visibility.Collapsed:Visibility.Visible;
   foreach(var x in sideButtons){((StackPanel)x.Value.Content).Children[1].Visibility=slim?Visibility.Collapsed:Visibility.Visible;x.Value.ToolTip=slim?x.Key==InstallPage?"Instalar":x.Key:null;}}
  double content=w-sideColumn.Width.Value,pad=Math.Max(18,Math.Min(40,content*.03));body.Margin=M(pad,0,pad,26);body.MaxWidth=1240;
  bool was=compact!=(h<700)||narrow!=(content<900);compact=h<700;narrow=content<900;
  scene.Head=HeadOf(page);scene.Frame();Highlight();if(was&&hero!=null)Go(page);
 }
 double HeadOf(string key)=>key=="Início"?(compact?178:214):compact?92:112;
 void Highlight(){
  foreach(var x in sideButtons){
   bool here=x.Key==page||page=="Licenças"&&x.Key=="Configurações"||page=="Licença AGPL"&&x.Key=="Configurações";x.Value.Background=here?B("1A3152"):Brushes.Transparent;
   var s=(StackPanel)x.Value.Content;((TextBlock)s.Children[1]).Foreground=B(here?White:"B4C5DE");var p=Map.FirstOrDefault(m=>m.Key==x.Key);((Image)s.Children[0]).Source=Sym(p?.Icon??(x.Key=="Novidades"?"sparkles":"settings"),here?Blue:"93A9C9",18).Source;
  }
 }
 void Header(){
  bool home=page=="Início";scene.Head=HeadOf(page);scene.Select(SceneId(page));scene.Frame();
  heading=Txt(LabelOf(page),home?34:26,White,true);var h=Stack(heading);h.VerticalAlignment=home?VerticalAlignment.Center:VerticalAlignment.Bottom;h.Margin=M(0,0,0,home?0:18);
  string sub=home?snap.subtitle:Subtitle(page);if(!string.IsNullOrEmpty(sub)){var t=Txt(sub,13.5,"B7C8E0");t.MaxHeight=38;t.TextTrimming=TextTrimming.CharacterEllipsis;h.Children.Add(Gap(t,4));}
  headActions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Left};h.Children.Add(headActions);
  hero=new Grid{MinHeight=scene.Head};hero.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(.62,GridUnitType.Star)});hero.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(.38,GridUnitType.Star)});hero.Children.Add(h);Add(hero,0);
 }
 void HeaderAction(FrameworkElement e){e.HorizontalAlignment=HorizontalAlignment.Left;if(page=="Início"){e.Margin=M(0,18,9);headActions.Children.Add(e);}else Add(e,0);}
 static int SceneId(string key){
  switch(key){
   case "Início":case "Busca":return 0;
   case "Rede":return 2;
   case InstallPage:case "Instalados":case "Debloat":return 3;
   case "Hardware":return 4;
   case "Backup":return 5;
   case "Privacidade":case "Políticas":case "Licenças":case "Licença AGPL":return 6;
   case "Processos":case "Inicialização":return 7;
   default:return 1;
  }
 }
 void Go(string name){
  if(name=="Catálogo"){filter=0;name=InstallPage;}
  if(page!=name){optFind="";flips.Clear();optNote="";if(page!="Busca")cameFrom=page;}
  if(name!="Início")live=null;if(name!="Hardware")hardwareLive=null;if(name!="Rede"){speedLive=null;watchLive=null;}
  page=name;if(name!="Busca"&&finder.Text!="")finder.Text="";Highlight();body.Children.Clear();fixedActions.Children.Clear();scroll.ScrollToTop();Header();
  if(runningSetup&&name!=InstallPage)Add(Btn("Instalação em andamento   ·   ver a fila",()=>OpenTab(3),"173762"),0);
  switch(name){
   case "Início":Home();return;
   case "Otimizar":case "Privacidade":case "Recursos":Options(name);return;
   case "Rede":NetPage();return;
   case "Hardware":HardwarePage();return;
   case "Inicialização":Startups();return;
   case "Processos":Processes();return;
   case "Serviços":AllServices();return;
   case "Políticas":PolicyPanel();return;
   case InstallPage:ShowCatalog();return;
   case "Instalados":Installed();return;
   case "Debloat":CleanPanel();return;
   case "Reparo":Repairs();return;
   case "Backup":BackupCenter();return;
   case "Busca":Results();return;
   case "Novidades":NewsPage();return;
   case "Configurações":SettingsPage();return;
   case "Licenças":Licenses();return;
   case "Licença AGPL":Add(Pill("arrow-left","Voltar",()=>Go("Licenças")),0);Info("Ajustes, políticas e leitura de estados adaptados do RyTuneX 1.8.1, de Rayen Ghanmi e colaboradores. O Vértice mudou a forma de gravar, guardar e conferir. Código-fonte em github.com/1Gorder/Vertice.");Add(Box(Txt(TuneMap.License,13,Soft)));return;
  }
 }
 void CleanPanel(){
  Add(Switches(new[]{"Remover aplicativos","Limpar arquivos"},cleanTab,k=>{cleanTab=k;cleanNote="";Go(page);}),0);Say(cleanNote);if(cleanTab==1)JunkPanel();else StorePanel();
 }
 void SettingsPage(){
  UpdateCard();
  void Option(string icon,string title,string note,bool on,Action act){var f=new Flip(title,on);f.Click+=(s,e)=>{act();Again();};Add(ItemRow(title,note,f,icon),8);}
  Option("arrow-down","Procurar atualizações","Ao abrir, pergunta ao GitHub se há versão nova. Nada é baixado sem você pedir.",Updater.Enabled,()=>Updater.Enabled=!Updater.Enabled);
  Option("layers","Cenários 3D","Desligado economiza memória e placa de vídeo.",!scene.Light,()=>scene.Economy(!scene.Light));
  if(!scene.Light)Option("activity","Movimento 3D","A cena acompanha o mouse.",scene.Moving,()=>scene.Motion(!scene.Moving));
  Add(ItemRow("Administrador",Ry.IsAdmin?"Ativo nesta janela. O Windows não pergunta de novo.":"Como administrador, o Windows não pergunta a cada lote.",Ry.IsAdmin?(UIElement)Chip("Ativo",Mint):Pill("shield-check","Reabrir como administrador",AdminRestart),"shield-check"),8);
  Add(ItemRow("Memória usada agora",OwnMemory(),Pill("history","Medir",Again),"memory-stick"),8);
  Add(ItemRow("Registros do Vértice","Relatórios de ajustes e cópias locais.",Pill("package-open","Abrir pasta",OpenRecords),"clipboard"),8);
  Add(ItemRow("Vértice "+Build.Version+"","Software livre, licença AGPL-3.0. Parte dos ajustes vem do RyTuneX.",Horizontal(Light("Procurar atualização",()=>LookForUpdate(true)),Gap(Pill("info","Licenças",()=>Go("Licenças")),0,0,0,8)),"badge-info"),8);
 }
 void Results(){
  string q=finder.Text.Trim();var found=new StackPanel();int n=0;
  void Hit(string icon,string title,string where,Action open){if(n++>=60)return;if(found.Children.Count>0)found.Children.Add(Separator());var b=Btn(Row(Horizontal(Sym(icon,Blue,17),Txt(title,14,White,true)),Cap(where)),open,"Transparent",0);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Padding=M(16,11,16,11);found.Children.Add(b);}
  void Open(string key,Action before=null){finder.Text="";before?.Invoke();Go(key);}
  foreach(var p in Map.Concat(new[]{new Place("","Novidades","sparkles"),new Place("","Configurações","settings")}))if(Includes(p.Label+" "+LabelOf(p.Key)+" "+Subtitle(p.Key),q)){var x=p;Hit(x.Icon,LabelOf(x.Key),"Página",()=>Open(x.Key));}
  string[] tabs={"Teste de velocidade","Estabilidade e ping","Servidores DNS","Ajustes de rede"};for(int i=0;i<4;i++)if(Includes(tabs[i],q)){int k=i;Hit("network",tabs[i],"Rede",()=>{dnsTab=k;Open("Rede");});}
  foreach(var key in new[]{"Otimizar","Privacidade","Recursos","Rede"})foreach(var o in OptionsOf(key).Where(o=>Includes(o.Title+" "+o.Note,q))){var x=o;string where=key;Hit("sliders-horizontal",x.Title,where,()=>{finder.Text="";if(where=="Rede")dnsTab=3;Go(where);optFind=x.Title;Again();});}
  if(n==0)Add(Box(Txt("Nada com “"+q+"”. Tente uma palavra mais curta, como mouse, DNS ou temperatura.",14,Soft)),0);else{Add(Box(found,Card,0,12),0);if(n>60)Info("Mostrando os primeiros 60 de "+n+".");}
 }
}

// ---------- 2.5 • ajustes, início e hardware ----------
partial class Shell{
 sealed class Opt{public string Key,Title,Note,Group,Icon="sliders-horizontal",Tag="",Color=Soft,Detail="";public bool On=>State==1||State==2&&Kept;public bool Kept;/* o Vértice já ligou */public int State;/* -2 sem efeito aqui, -1 não existe, 0 desligado, 1 ligado, 2 em parte */public bool CanOff,Good,Shut;public Ry.Item Sys;public int Mine=-1;}
 readonly Dictionary<string,bool> flips=new Dictionary<string,bool>();string optFind="",optNote="";int optMode=-1;
 // Ajustes que o Windows recusou ou que não têm alvo neste PC. Valem até a próxima versão do Windows, que pode mudar isso.
 const string MemoKey=@"Software\Vertice",MemoName="SemEfeito";static Dictionary<string,string> noEffect;
 static string WinBuild{get{try{return Convert.ToString(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion","CurrentBuildNumber",""));}catch{return "";}}}
 static string WhyNot(Ry.Result r)=>r==null||r.Good>0?null:r.Failed>0&&r.Message.Contains("Bloqueado pelo Windows")?"O Windows bloqueia este ajuste nesta versão.":r.Failed==0&&r.Skipped>0?"Não se aplica a este PC.":null;
 static Dictionary<string,string> NoEffect{get{
  if(noEffect!=null)return noEffect;var d=new Dictionary<string,string>();
  try{
   var s=Registry.GetValue(@"HKEY_CURRENT_USER\"+MemoKey,MemoName,null) as string;
   if(s==null){ // primeira vez: aproveita o último relatório de ajustes
    var last=new DirectoryInfo(Setup.Root).GetFiles("ajustes-*.txt").OrderByDescending(f=>f.Name).Take(4);
    foreach(var f in last)foreach(var l in File.ReadAllLines(f.FullName)){var a=l.Split(new[]{"   |   "},StringSplitOptions.None);if(a.Length<5||Ry.Find(a[0])==null||d.ContainsKey(a[0])||!a[3].StartsWith("feitos 0,"))continue;if(a[4].Contains("Bloqueado pelo Windows"))d[a[0]]="O Windows bloqueia este ajuste nesta versão.";else if(a[4].Contains("Não se aplica"))d[a[0]]="Não se aplica a este PC.";}
   }else{var lines=s.Split('\n');if(lines[0]==WinBuild)foreach(var l in lines.Skip(1)){int i=l.IndexOf('|');if(i>0)d[l.Substring(0,i)]=l.Substring(i+1);}}
  }catch{}return noEffect=d;
 }}
 static void Remember(IEnumerable<Ry.Result> results){
  var d=NoEffect;foreach(var r in results){var why=WhyNot(r);if(why==null)d.Remove(r.Tag);else d[r.Tag]=why;}
  try{Registry.SetValue(@"HKEY_CURRENT_USER\"+MemoKey,MemoName,WinBuild+string.Concat(d.Select(x=>"\n"+x.Key+"|"+x.Value)));}catch{}
 }
 // Opções da conta que gravam o mesmo valor de um ajuste do sistema aparecem uma vez só.
 static readonly HashSet<int> Twins=new HashSet<int>(Enumerable.Range(0,Engine.Items.Length).Where(i=>Ry.Touches(Engine.Items[i].Path,Engine.Items[i].Name)));
 static int PageId(string key)=>key=="Otimizar"?0:key=="Privacidade"?1:key=="Recursos"?2:3;
 static readonly string[] Themes={"Jogos, mouse e teclado","Desempenho do sistema","Memória e disco","Proteção e acesso","Explorador e menus","Loja, pesquisa e drivers","Windows Update, escolha só um",
  "Coleta de dados","Anúncios e sugestões","Pesquisa e histórico","Digitação e voz","Contas e sincronização","Localização e aparelhos","Rede e compartilhamento","Sugestões e dados da sua conta",
  "Barra de tarefas e Iniciar","Explorador e botão direito","Inteligência artificial","Avisos e relatórios","Aparência e digitação","Serviços do Windows","Resposta da conexão","Protocolos e compartilhamento","Aparência e barra de tarefas"};
 // Ajustes do sistema e da conta aparecem juntos, por assunto.
 IEnumerable<Opt> OptionsOf(string key)=>Gather(key).OrderBy(x=>{int i=Array.IndexOf(Themes,x.Group);return i<0?99:i;});
 IEnumerable<Opt> Gather(string key){
  int id=PageId(key);
  foreach(var x in RyOf(id)){
   string why=null;Ry.State s=default(Ry.State);ryState?.TryGetValue(x.Tag,out s);if(x.Retired&&!s.Saved)continue;string fit=x.Retired?"Aposentado: não mostrou ganho. Desligue para voltar ao padrão do Windows.":x.Why;
   string tag=x.Level==1?"Moderado":x.Level==2?"Cuidado":x.Level==3?"Visual":"";
   yield return new Opt{Key="s"+x.Tag,Sys=x,Title=x.Title,Note=x.Note,Group=x.Group,Tag=tag,Color=RyColors[x.Level],Kept=s.Saved,State=s.Full?1:NoEffect.TryGetValue(x.Tag,out why)?-2:s.Absent?-1:s.Part?2:0,CanOff=true,Good=x.Rec&&!x.Update,Detail=why!=null&&!s.Full?why:s.Part?(s.Saved?"Ligado em parte: ":"")+s.Good+" de "+s.Total+" valores aplicados":s.Full&&Pc.Now?.Locked(x.Tag)!=null?"Um anti-cheat instalado pode exigir essa proteção. Desligue este ajuste.":fit??"",Shut=Pc.Now?.Locked(x.Tag)!=null&&!s.Full&&!s.Part};
  }
  if(id>1)yield break;
  foreach(int i in Engine.Section(key).Where(i=>!Twins.Contains(i)).OrderBy(Priority)){
   var a=Engine.Items[i];int v=Engine.Read(i),bk=Engine.Backup(i);bool on=v==a.Goal;
   yield return new Opt{Key="m"+i,Mine=i,Title=a.Title,Note=a.Note,Icon=a.Icon,Group=a.Domain==0?"Jogos, mouse e teclado":a.Domain==2?"Aparência e barra de tarefas":"Sugestões e dados da sua conta",Tag=a.Taste?"Gosto pessoal":"",Color=Violet,State=!a.Valid(v)?-1:on?1:0,CanOff=bk>=-1||!a.Input,Good=a.DefaultFor(1),Detail=on||!a.Valid(v)?"":"Agora: "+a.Describe(v).ToLower(Logic.Pt)};
  }
 }
 bool NeedState(){
  if(ryState!=null)return false;
  if(testing){string sid=Ry.Sid;ryState=Ry.All.ToDictionary(x=>x.Tag,x=>Ry.Read(x,sid));return false;}
  if(IsLoaded)RyLoad();return true;
 }
 void Options(string key){
  Say(optNote);
  if(rySaving){var wait=Stack(ryLive=Txt(ryStep,16,White,true),Gap(Cap("Não feche o Vértice. Alguns ajustes levam alguns minutos."),5));Add(Box(wait,Card,22,12),optNote==""?0:10);return;}
  if(NeedState()){Add(Box(Txt("Lendo a configuração atual do Windows…",14,Soft)),0);return;}
  var all=OptionsOf(key).ToArray();var list=all.Where(x=>x.State>=0).ToArray();var idle=all.Where(x=>x.State==-2).ToArray();
  if(key=="Otimizar")GameCard();
  // Filtro e perfis na mesma linha.
  var holder=new StackPanel();FrameworkElement search;Action draw=null,bar=null;
  Find("Filtrar nesta página",optFind,t=>{optFind=t;draw();},out search);
  var line=new Grid();line.ColumnDefinitions.Add(new ColumnDefinition());line.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});line.Children.Add(search);
  if(key!="Rede"){
   var picks=Switches(new[]{"Seguro","Recomendado","Completo"},optMode,m=>{
    optMode=m;flips.Clear();
    foreach(var o in list)if(o.State!=1&&(o.Sys!=null?!o.Sys.Update&&(m==0?o.Sys.Rec&&!o.Sys.Reboot:m==1?o.Sys.Rec:o.Sys.Level<=1&&o.Sys.Why==null):Engine.Items[o.Mine].DefaultFor(m)))flips[o.Key]=true;
    if(flips.Count==0)optNote="Tudo desse perfil já está ligado nesta página.";else optNote="";Again();});
   picks.Margin=M(10);picks.ToolTip="Marca os ajustes de um perfil. Nada muda até você aplicar.";Attach(line,picks,1,0);
  }
  Add(line,optNote==""&&key!="Otimizar"?0:14);
  int on=list.Count(x=>x.State==1);var saved=list.Where(x=>x.State!=0&&(x.Sys!=null?ryState[x.Sys.Tag].Saved:Engine.Backup(x.Mine)>=-1)).ToArray();
  var count=Cap(on+" de "+list.Length+" ligados"+(all.Length>list.Length+idle.Length?"   ·   "+(all.Length-list.Length-idle.Length)+" não existem neste PC":"")+(idle.Length>0?"   ·   "+idle.Length+" sem efeito aqui":""));
  var tools=Horizontal(Light("Ler de novo",()=>{ryState=null;optNote="";flips.Clear();Again();}));
  if(saved.Length>0)tools.Children.Add(Light("Desligar o que o Vértice ligou",()=>{flips.Clear();optMode=-1;foreach(var o in saved)flips[o.Key]=false;Again();}));
  Add(Row(count,tools),8);Add(holder,0);
  bar=()=>{
   fixedActions.Children.Clear();int up=flips.Count(x=>x.Value),down=flips.Count-up;if(flips.Count==0)return;
   var words=(up>0?up+" para ligar":"")+(up>0&&down>0?"   ·   ":"")+(down>0?down+" para desligar":"");
   Fixed(Row(Stack(Txt(words,15,White,true),Cap("Os valores atuais ficam guardados antes de mudar.")),Horizontal(Pill("x","Descartar",()=>{flips.Clear();optMode=-1;Again();}),Gap(Pill("check","Aplicar",()=>ApplyFlips(key),true),0,0,0,9))));
  };
  draw=()=>{
   holder.Children.Clear();string group=null;StackPanel card=null;
   foreach(var item in list.Where(x=>Includes(x.Title+" "+x.Note,optFind))){
    var o=item;if(o.Group!=group){group=o.Group;holder.Children.Add(Gap(H(group),holder.Children.Count==0?6:22,0,9));card=new StackPanel();holder.Children.Add(Box(card,Card,0,12));}
    if(card.Children.Count>0)card.Children.Add(Separator());
    var detail=Txt("",12,Soft,true);var words=Stack(Txt(o.Title,14.5,White,true),Gap(Txt(o.Note,13,Soft),2),Gap(detail,3));
    var f=new Flip(o.Title,false);Border row=null;
    Action paint=()=>{
     bool want;bool pending=flips.TryGetValue(o.Key,out want);bool value=pending?want:o.On;
     f.Set(value,pending||o.State==2?"FFC07F":"43C6FF");f.IsEnabled=!o.Shut&&(o.State!=1||o.CanOff);if(!f.IsEnabled)f.ToolTip=o.Shut?o.Detail:"Já era assim antes do Vértice.";
     detail.Text=pending?(want?"Vai ligar quando você aplicar":"Vai voltar ao valor anterior"):o.Detail;detail.Foreground=B(pending?Amber:o.State==2?Amber:"8FA6C6");detail.Visibility=detail.Text==""?Visibility.Collapsed:Visibility.Visible;
     row.Background=pending?B("182338"):Brushes.Transparent;
    };
    f.Click+=(s,e)=>{
     bool want;bool value=flips.TryGetValue(o.Key,out want)?want:o.On;value=!value;
     if(value==o.On)flips.Remove(o.Key);else flips[o.Key]=value;optMode=-1;
     if(value&&o.Sys!=null&&o.Sys.Update){foreach(var z in list.Where(z=>z.Sys!=null&&z.Sys.Update&&z!=o)){if(z.On)flips[z.Key]=false;else flips.Remove(z.Key);}double y=scroll.VerticalOffset;draw();bar();scroll.ScrollToVerticalOffset(y);return;}
     paint();bar();
    };
    var right=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=M(18)};
    if(o.Tag!="")right.Children.Add(Gap(Chip(o.Tag,o.Color),0,10));if(o.Sys!=null&&o.Sys.Reboot)right.Children.Add(Gap(Chip("Pede reinício","93B9E5"),0,10));right.Children.Add(f);
    row=new Border{Child=Row(words,right),Padding=M(16,12,14,12),CornerRadius=new CornerRadius(11)};paint();card.Children.Add(row);
   }
   var dead=idle.Where(x=>Includes(x.Title+" "+x.Note,optFind)).ToArray();
   if(dead.Length>0){holder.Children.Add(Gap(H("Sem efeito neste PC"),holder.Children.Count==0?6:22,0,9));var c=new StackPanel();foreach(var o in dead){if(c.Children.Count>0)c.Children.Add(Separator());c.Children.Add(new Border{Child=Stack(Txt(o.Title,14.5,Soft,true),Gap(Cap(o.Detail),2)),Padding=M(16,11,14,11)});}holder.Children.Add(Box(c,Card,0,12));}
   if(holder.Children.Count==0)holder.Children.Add(Gap(Box(Txt("Nenhum ajuste com esse nome nesta página.",14,Soft)),8));
  };
  draw();bar();
  if(key=="Otimizar")Add(ItemRow("Reaplicar depois de uma atualização","O Windows pode desfazer ajustes ao se atualizar. Isto repete só os que mudaram.",Enable(Pill("history","Reaplicar",()=>{flips.Clear();foreach(var x in Ry.All.Where(x=>ryState[x.Tag].Saved&&!ryState[x.Tag].Full))flips["s"+x.Tag]=true;ApplyFlips(key);}),Ry.All.Any(x=>ryState[x.Tag].Saved&&!ryState[x.Tag].Full)),"history"),22);
  if(key!="Rede")Add(ItemRow("Explorador do Windows","Reinicia a barra de tarefas e as pastas para mostrar mudanças visuais.",Pill("panels-top-left","Reiniciar",()=>{if(!Blocked24()&&Ask("Explorer","As janelas de pastas abertas serão fechadas. Continuar?"))RestartExplorer();}),"panels-top-left"),key=="Otimizar"?8:22);
 }
 async void ApplyFlips(string key){
  if(Blocked24()||flips.Count==0)return;
  var on=flips.Where(x=>x.Value&&x.Key[0]=='s').Select(x=>x.Key.Substring(1)).ToArray();var off=flips.Where(x=>!x.Value&&x.Key[0]=='s').Select(x=>x.Key.Substring(1)).ToArray();
  var mine=flips.Where(x=>x.Key[0]=='m').ToDictionary(x=>int.Parse(x.Key.Substring(1),CultureInfo.InvariantCulture),x=>x.Value);
  var care=on.Select(Ry.Find).Where(x=>x!=null&&x.Level==2).ToArray();int up=flips.Count(x=>x.Value),down=flips.Count-up;
  if(!Ask("Aplicar ajustes",(up>0?"Ligar "+up+" ajuste(s)":"")+(up>0&&down>0?" e desligar ":down>0?"Desligar ":"")+(down>0?down+"":"")+"?"+(care.Length>0?"\n\nATENÇÃO\n"+string.Join("\n",care.Take(6).Select(x=>x.Title+": "+x.Note)):"")+"\n\nO Vértice guarda os valores atuais"+(on.Length>0?" e tenta criar um ponto de restauração":"")+"."+(on.Length+off.Length>0&&!Ry.IsAdmin?" O Windows pedirá permissão uma vez.":"")))return;
  flips.Clear();optMode=-1;await Change(on,off,mine);if(!closed)Go(key);
 }
 async Task<bool> Change(string[] on,string[] off,Dictionary<int,bool> mine){
  string text="";bool fine=true,admin=false;
  if(on.Length+off.Length>0){fine=await SysChange(on,off);text=ryNote;ryNote="";if(!fine&&mine.Count>0&&text.StartsWith("Permissão")){optNote=text;return false;}}
  if(mine.Count>0){
   admin=mine.Keys.Any(i=>Engine.Items[i].Path.IndexOf(@"\Policies\",StringComparison.OrdinalIgnoreCase)>=0);rySaving=true;ryStep=admin?"Aguardando a permissão do Windows…":"Gravando na sua conta…";if(!closed)Go(page);
   var left=new List<string>();int good=0;
   try{await Task.Run(()=>{var e=Engine.Live();foreach(var x in mine){bool ok=x.Value?e.TurnOn(x.Key):e.TurnOff(x.Key);if(ok)good++;else left.Add(Engine.Items[x.Key].Title);}});}finally{rySaving=false;}
   ShellRefresh.Notify();text+=(text==""?"":"\n")+good+" de "+mine.Count+" conferidos na sua conta."+(left.Count>0?" Pendências: "+string.Join(", ",left)+".":"");
  }
  optNote=text;return fine;
 }
 async Task<bool> SysChange(string[] on,string[] off){
  var items=on.Concat(off).Select(Ry.Find).Where(x=>x!=null).ToArray();var wantOn=new HashSet<string>(on);if(items.Length==0)return true;
  rySaving=true;ryStep="Aguardando a permissão do Windows…";ryNote="";Go(page);
  try{
   var all=new List<Ry.Result>();bool refused=false;
   foreach(var group in items.Select((x,i)=>new{x,i}).GroupBy(z=>z.i/150)){
    var got=await AsAdmin("mix",group.Select(z=>(wantOn.Contains(z.x.Tag)?"+":"-")+z.x.Tag),s=>{ryStep=s;if(ryLive!=null)ryLive.Text=s;});
    if(got==null){refused=true;break;}all.AddRange(got);
   }
   if(refused&&all.Count==0){ryNote="Permissão recusada. Nada foi alterado.";return false;}
   LiveInput();ShellRefresh.Notify();
   string sid=Ry.Sid;var fresh=await Task.Run(()=>Ry.All.ToDictionary(x=>x.Tag,x=>Ry.Read(x,sid)));ryState=fresh;
   int good=items.Count(x=>wantOn.Contains(x.Tag)?fresh[x.Tag].Full:!fresh[x.Tag].Saved&&!fresh[x.Tag].Full);
   var failed=items.Where(x=>wantOn.Contains(x.Tag)?!fresh[x.Tag].Full:fresh[x.Tag].Saved||fresh[x.Tag].Full).ToArray();
   ryNote=good+" de "+items.Length+" conferidos no Windows."+(failed.Length>0?"\nPendências: "+string.Join("; ",failed.Take(8).Select(x=>{var r=all.FirstOrDefault(z=>z.Tag==x.Tag);return x.Title+(r!=null&&r.Message!=""?" ("+r.Message+")":"");})):"")+(items.Any(x=>x.Reboot)?"\nReinicie o PC para concluir.":"");
   Remember(all.Where(r=>wantOn.Contains(r.Tag)));SaveReport(on.Length>0,items,all,fresh);
   if(items.Any(x=>x.Shell)&&Ask("Explorer","Reiniciar o Explorador agora para mostrar as mudanças? As janelas de pastas abertas serão fechadas."))RestartExplorer();
   return true;
  }catch(Exception e){ryNote="A operação não terminou: "+e.Message;ryState=null;return false;}
  finally{rySaving=false;ryLive=null;}
 }
 void GameLeft(out string[] tags,out int[] mine){tags=GameSystem().Where(x=>!ryState[x.Tag].Full&&!ryState[x.Tag].Absent&&!NoEffect.ContainsKey(x.Tag)).Select(x=>x.Tag).ToArray();mine=GameAccount().Where(i=>!Twins.Contains(i)&&Engine.Items[i].Valid(Engine.Read(i))&&Engine.Read(i)!=Engine.Items[i].Goal).ToArray();}
 Button GameButton(){
  if(ryState==null||rySaving)return Enable(Pill("gamepad-2","Máximo para jogos",()=>{},true),false);
  string[] tags;int[] mine;GameLeft(out tags,out mine);int n=tags.Length+mine.Length;
  return n==0?Enable(Pill("check","Máximo para jogos ativo",()=>{}),false):Pill("gamepad-2","Máximo para jogos",()=>GameMax(tags,mine),true);
 }
 void GameCard(){
  string[] tags;int[] mine;GameLeft(out tags,out mine);int n=tags.Length+mine.Length;
  var left=new DockPanel();left.Children.Add(Sym("gamepad-2",Blue,24));left.Children.Add(Gap(Stack(Txt("Máximo para jogos",16,White,true),Gap(Txt(n==0?"Tudo ligado e conferido.":"Faltam "+n+" ajustes de desempenho, mouse, teclado e rede. Não inclui itens de Cuidado nem de gosto pessoal.",13,Soft),2)),0,16,0,4));
  Add(Box(Row(left,GameButton()),"10233A",16,12),optNote==""?0:10);
 }
 async void GameMax(string[] tags,int[] mine){
  if(Blocked24()||!Ask("Máximo para jogos","Ligar "+tags.Length+" ajustes do sistema e "+mine.Length+" da sua conta?\n\nA captura da Game Bar e a hibernação serão desligadas. Os valores atuais ficam guardados para desfazer."+(Ry.IsAdmin?"":" O Windows pedirá permissão uma vez.")))return;
  Go("Otimizar");await Change(tags,new string[0],mine.ToDictionary(i=>i,i=>true));if(!closed)Go("Otimizar");
 }

 // ---------- início ----------
 sealed class HomeLive{public TextBlock Cpu,CpuSub,Gpu,GpuSub,Ram,RamSub,Down,Up;public Area CpuArea,GpuArea,RamArea,DownArea,UpArea;}
 HomeLive live;GpuSense sense;volatile GpuSense.Card[] gpuNow=new GpuSense.Card[0];bool senseBusy;readonly List<double> gpuPast=new List<double>();
 static double Load(GpuSense.Card[] c)=>c.Length==0?-1:c.Max(x=>x.Load);
 static GpuSense.Card Main(GpuSense.Card[] c)=>c.OrderByDescending(x=>x.Load).ThenByDescending(x=>x.Temp).FirstOrDefault();
 Border LiveCard(string icon,string title,string color,Action open,Area[] areas,params FrameworkElement[] words){
  var g=new Grid{Height=compact?126:140,ClipToBounds=true};foreach(var a in areas){a.Height=54;a.VerticalAlignment=VerticalAlignment.Bottom;g.Children.Add(a);}
  var s=Stack(Horizontal(Sym(icon,color,17),Txt(title,13.5,Soft,true)));s.Margin=M(16,14,10);foreach(var w in words)s.Children.Add(w);g.Children.Add(s);
  var b=Btn(g,open,"Transparent",12);b.Padding=new Thickness(0);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;System.Windows.Automation.AutomationProperties.SetName(b,title);return Box(b,Card,0,12);
 }
 void Home(){
  if(!NeedState()){HeaderAction(GameButton());HeaderAction(Pill("sliders-horizontal","Ver ajustes",()=>Go("Otimizar")));}else HeaderAction(GameButton());
  if(fresh!=null)UpdateCard();Say(optNote,Blue,fresh!=null?10:0);
  // Nota: só o que é recomendado e existe neste PC.
  var keys=new[]{"Otimizar","Privacidade","Recursos","Rede"};var parts=keys.Select(k=>{var o=OptionsOf(k).Where(x=>x.Good&&x.State>=0).ToArray();return new{k,total=o.Length,ok=o.Count(x=>x.State==1)};}).ToArray();
  bool ready=ryState!=null;int ok=parts.Sum(x=>x.ok),total=parts.Sum(x=>x.total);double part=total==0?0:(double)ok/total;
  var ring=new Ring(Blue,9){Width=104,Height=104};ring.Show(ready?part:-1);var dial=new Grid{Width=104,Height=104,Margin=M(4,2,24,2)};dial.Children.Add(ring);var big=Num(ready?Math.Round(part*100)+"%":"…",25);big.HorizontalAlignment=HorizontalAlignment.Center;dial.Children.Add(big);
  var bars=new UniformGrid{Columns=narrow?2:4};string[] tone={Blue,Violet,Mint,"E994DA"};
  for(int i=0;i<4;i++){var p=parts[i];string key=p.k;var b=Btn(Stack(Row(Txt(key,13,White,true),Num(ready?p.ok+"/"+p.total:"…",12.5,Soft)),Bar(p.total==0||!ready?0:100d*p.ok/p.total,tone[i])),()=>{if(key=="Rede")dnsTab=3;Go(key);},"Transparent",8);b.Padding=M(10,8,10,8);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;bars.Children.Add(b);}
  var text=Stack(Gap(Txt(ready?ok+" de "+total+" ajustes recomendados ligados":"Lendo o Windows…",17,White,true),0,0,2,10),Gap(Cap("Conta apenas o que é recomendado e existe neste PC. Não mede FPS."),0,0,10,10),bars);text.VerticalAlignment=VerticalAlignment.Center;
  var score=new DockPanel();score.Children.Add(dial);score.Children.Add(text);Add(Box(score,Card,16,14),optNote==""&&fresh==null?0:10);

  var l=live=new HomeLive{Cpu=Num("—",26),CpuSub=Cap(""),Gpu=Num("—",26),GpuSub=Cap(""),Ram=Num("—",26),RamSub=Cap(""),Down=Num("—",19),Up=Num("—",19),CpuArea=new Area(Blue),GpuArea=new Area(Violet),RamArea=new Area(Mint),DownArea=new Area(Blue),UpArea=new Area(Violet)};
  var cards=new FrameworkElement[]{LiveCard("cpu","Processador",Blue,()=>Go("Hardware"),new[]{l.CpuArea},Gap(l.Cpu,8),l.CpuSub),LiveCard("gamepad-2","Placa de vídeo",Violet,()=>Go("Hardware"),new[]{l.GpuArea},Gap(l.Gpu,8),l.GpuSub),LiveCard("memory-stick","Memória",Mint,()=>Go("Hardware"),new[]{l.RamArea},Gap(l.Ram,8),l.RamSub),
   LiveCard("network","Rede",Blue,()=>{dnsTab=0;Go("Rede");},new[]{l.UpArea,l.DownArea},Gap(Horizontal(Sym("arrow-down",Blue,14),l.Down),9),Gap(Horizontal(Sym("arrow-up",Violet,14),l.Up),2))};
  if(narrow){Add(Columns(cards[0],cards[1]),12);Add(Columns(cards[2],cards[3]),12);}else Add(Columns(cards),12);
  LiveHome();
  Border List(string title,params Button[] rows){var s=Stack(Gap(H(title),14,0,12,16));foreach(var r in rows){s.Children.Add(Separator());s.Children.Add(r);}return Box(s,Card,0,12);}
  Button Line(string icon,string label,string value,Action open){var b=Btn(Row(Horizontal(Sym(icon,Blue,17),Txt(label,14)),Horizontal(Gap(Num(value,13.5,Soft),0,10),Sym("chevron-right",Soft,15))),open,"Transparent",0);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Padding=M(16,11,6,11);return b;}
  var one=List("Sistema",Line("layout-grid","Programas instalados",Count(snap.apps),()=>Go("Instalados")),Line("activity","Processos abertos",Count(snap.processes),()=>Go("Processos")),Line("server","Serviços em execução",Count(snap.running),()=>{svcShow=1;Go("Serviços");}),Line("hard-drive","Disco do Windows",snap.used<0?"—":Math.Round(snap.used)+"% usado",()=>{cleanTab=1;Go("Debloat");}));
  var two=List("Atalhos",Line("gauge","Testar a internet","",()=>{dnsTab=0;Go("Rede");}),Line("package-open","Instalar programas","",()=>OpenTab(0)),Line("trash-2","Limpar arquivos","",()=>{cleanTab=1;Go("Debloat");}),Line("gamepad-2","Salvar os saves dos jogos","",()=>{backupTab=2;Go("Backup");}));
  Add(Columns(one,two),12);
 }
 void Push(double[] v){history.Add(v);if(history.Count>60)history.RemoveAt(0);LiveHome();LiveHardware();}
 void PushGpu(GpuSense.Card[] c){gpuNow=c;gpuPast.Add(Load(c));if(gpuPast.Count>60)gpuPast.RemoveAt(0);}
 static string Deg(double t)=>t<0?"":Math.Round(t)+" °C";
 void LiveHome(){
  var l=live;if(l==null||history.Count==0)return;var a=history[history.Count-1];double t=CpuTemp();
  l.Cpu.Text=a[0]<0?"—":Math.Round(a[0])+"%";l.CpuSub.Text=t>0?Deg(t):"Uso agora";l.CpuArea.Show(history.Select(x=>x[0]),100);
  var g=Main(gpuNow);double load=g!=null&&g.Load>=0?g.Load:a.Length>7?a[7]:-1;l.Gpu.Text=load<0?"—":Math.Round(load)+"%";l.GpuSub.Text=g!=null&&g.Temp>0?Deg(g.Temp):load<0?"Sem leitura do driver":"Uso agora";l.GpuArea.Show(gpuNow.Length>0?gpuPast:history.Select(x=>x.Length>7?x[7]:-1).ToList(),100);
  l.Ram.Text=a[1]<0?"—":Math.Round(a[1])+"%";l.RamSub.Text=Logic.F(a[4]," de ")+Logic.F(a[5]," GB");l.RamArea.Show(history.Select(x=>x[1]),100);
  double top=Math.Max(1,history.Max(x=>Math.Max(x[3],x[6]))*1.15);l.Down.Text=Logic.F(a[3]," Mbps");l.Up.Text=Logic.F(a[6]," Mbps");l.DownArea.Show(history.Select(x=>x[3]),top);l.UpArea.Show(history.Select(x=>x[6]),top);
 }
 async Task Beat(){
  if(closed||WindowState==WindowState.Minimized||page!="Início"&&page!="Hardware")return;
  _=Sample();
  if(senseBusy)return;senseBusy=true;
  try{var c=await Task.Run(()=>{if(sense==null)sense=new GpuSense();return sense.Read();});if(!closed){PushGpu(c);LiveHardware();}}catch{}finally{senseBusy=false;}
 }

 // ---------- hardware ----------
 sealed class HardLive{public TextBlock CpuT,CpuLoad,CpuClock,CpuNote,Ram,RamSub;public Area CpuArea,RamArea;public StackPanel Gpus,Disks;public Dictionary<string,TextBlock> Gpu=new Dictionary<string,TextBlock>();public Area GpuArea;public FrameworkElement CpuAction;public int Cards=-1;}
 HardLive hardwareLive;string cpuToken="",senseNote="";CpuSense cpuDirect;double cpuRead=-1;DateTime disksAt;DiskSense.Disk[] disks;bool disksBusy,senseStarting;
 double CpuTemp()=>cpuRead;
 void ReadCpu(){
  if(cpuDirect!=null){cpuRead=cpuDirect.Read();return;}
  if(cpuToken=="")return;string e;double t=SenseHost.Hear(cpuToken,out e);if(t==-2){if(!senseStarting){cpuRead=-1;cpuToken="";senseNote="A leitura foi encerrada.";}return;}senseStarting=false;cpuRead=t;senseNote=e;
 }
 static StackPanel Fact(string label,TextBlock value){value.FontSize=17;return Stack(Cap(label),Gap(value,1));}
 static string Heat(double t)=>t<0?White:t>=90?Danger:t>=80?Amber:White;
 void HardwarePage(){
  var h=hardwareLive=new HardLive{CpuT=Num("—",40),CpuLoad=Num("—",17),CpuClock=Num("—",17),CpuNote=Cap(""),Ram=Num("—",40),RamSub=Cap(""),CpuArea=new Area(Blue),RamArea=new Area(Mint),Gpus=new StackPanel(),Disks=new StackPanel()};
  var lines=(snap.inventory??"").Split('\n');h.RamArea.Height=52;h.CpuArea.MinHeight=52;
  var action=new ContentControl{Focusable=false};h.CpuAction=action;
  FrameworkElement Fill(StackPanel top,Area a){var d=new DockPanel();DockPanel.SetDock(top,Dock.Top);d.Children.Add(top);if(a!=null)d.Children.Add(Gap(a,12));return d;}
  var cpu=Box(Fill(Stack(Horizontal(Sym("cpu",Blue,18),H("Processador")),Gap(Cap(lines.Length>1?lines[1].Trim():"Consultando…"),3),Gap(h.CpuT,12),Gap(h.CpuNote,1),Gap(Columns(Fact("Uso",h.CpuLoad),Fact("Frequência",h.CpuClock)),12),action),h.CpuArea),Card,18,12);
  var ram=Box(Stack(Horizontal(Sym("memory-stick",Mint,18),H("Memória")),Gap(Cap("Uso do PC inteiro"),3),Gap(h.Ram,12),Gap(h.RamSub,1),Gap(h.RamArea,14)),Card,18,12);
  h.GpuArea=new Area(Violet){MinHeight=40};var gpuBox=Box(Fill(h.Gpus,h.GpuArea),Card,18,12);var store=Box(Stack(Horizontal(Sym("hard-drive","E994DA",18),H("Discos")),h.Disks),Card,18,12);
  if(narrow){Add(Columns(cpu,gpuBox),0);Add(Columns(ram,store),12);}else Add(Columns(cpu,gpuBox,Stack(ram,Gap(store,12))),0);
  DrawDisks();PaintCpuAction();LiveHardware();
  PcPanel();StressPanel();
  Add(Box(Stack(H("Componentes"),Gap(Txt((snap.inventory??"Consultando…").Replace("\n\n","\n").Trim(),13.5,Soft),8)),Card,18,12),12);
 }
 void PaintCpuAction(){
  var h=hardwareLive;if(h==null)return;var host=(ContentControl)h.CpuAction;
  if(cpuToken!=""||cpuDirect!=null){host.Content=null;return;}
  bool has=CpuSense.Installed;host.Content=Gap(has?Pill("activity","Ler temperatura",StartCpu,true):Pill("shield-check","Ativar temperatura",InstallCpu),14);((FrameworkElement)host.Content).HorizontalAlignment=HorizontalAlignment.Left;
 }
 void LiveHardware(){
  var h=hardwareLive;if(h==null)return;ReadCpu();
  if(history.Count>0){
   var a=history[history.Count-1];h.CpuLoad.Text=a[0]<0?"—":Math.Round(a[0])+"%";h.CpuClock.Text=meter.Clock<=0?"—":(meter.Clock/1000).ToString("0.00",Logic.Pt)+" GHz";h.CpuArea.Show(history.Select(x=>x[0]),100);
   h.Ram.Text=a[1]<0?"—":Math.Round(a[1])+"%";h.RamSub.Text=Logic.F(a[4]," GB em uso de ")+Logic.F(a[5]," GB");h.RamArea.Show(history.Select(x=>x[1]),100);
  }
  h.CpuT.Text=cpuRead>0?Deg(cpuRead):"—";h.CpuT.Foreground=B(Heat(cpuRead));
  h.CpuNote.Text=cpuRead>0?"Temperatura do processador":senseNote!=""?senseNote:cpuToken!=""?"Esperando a primeira leitura…":CpuSense.Installed?"O Windows pede permissão para ler o processador.":"A temperatura do processador precisa de um leitor opcional.";
  var cards=gpuNow;
  if(h.Cards!=cards.Length){
   h.Cards=cards.Length;h.Gpus.Children.Clear();h.Gpu.Clear();
   if(cards.Length==0){h.Gpus.Children.Add(Horizontal(Sym("gamepad-2",Violet,18),H("Placa de vídeo")));h.Gpus.Children.Add(Gap(Txt(sense==null?"Lendo o driver…":(SystemData.Gpus().FirstOrDefault()??"")+"\n"+(sense.Why!=""?sense.Why:"O driver não informou temperatura."),13.5,Soft),8));}
   for(int i=0;i<cards.Length;i++){
    if(i>0)h.Gpus.Children.Add(Gap(Separator(),16,0,16));TextBlock T(string k,double size){var t=Num("—",size);h.Gpu[i+k]=t;return t;}
    h.Gpus.Children.Add(Horizontal(Sym("gamepad-2",Violet,18),H("Placa de vídeo")));h.Gpus.Children.Add(Gap(Cap(cards[i].Name),3));h.Gpus.Children.Add(Gap(T("temp",40),12));h.Gpus.Children.Add(Gap(Cap("Temperatura da placa"),1));
    h.Gpus.Children.Add(Gap(Columns(Fact("Uso",T("load",17)),Fact("Ventoinha",T("fan",17))),12));h.Gpus.Children.Add(Gap(Columns(Fact("Frequência",T("clock",17)),Fact("Consumo",T("power",17))),10));h.Gpus.Children.Add(Gap(Fact("Memória de vídeo",T("used",17)),10));
   }
  }
  for(int i=0;i<cards.Length;i++){var c=cards[i];void Put(string k,string v){h.Gpu[i+k].Text=v;}
   Put("temp",c.Temp<0?"—":Deg(c.Temp));h.Gpu[i+"temp"].Foreground=B(Heat(c.Temp));Put("load",c.Load<0?"—":Math.Round(c.Load)+"%");Put("fan",c.Rpm>=0?Math.Round(c.Rpm)+" rpm":c.Fan>=0?Math.Round(c.Fan)+"%":"—");Put("clock",c.Clock<0?"—":Math.Round(c.Clock)+" MHz");Put("power",c.Power<0?"—":Math.Round(c.Power)+" W");Put("used",c.Used<0?"—":Logic.F(c.Used," GB")+(c.Total>0?" de "+Logic.F(c.Total," GB"):" em uso"));}
  h.GpuArea?.Show(gpuPast,100);
  if(!testing&&!disksBusy&&(disks==null||(DateTime.Now-disksAt).TotalSeconds>20))LoadDisks();
 }
 async void LoadDisks(){disksBusy=true;try{var d=await Task.Run(()=>DiskSense.Read());if(cpuToken!=""){var extra=SenseHost.Disks(cpuToken);foreach(var x in d)if(x.Temp<0&&extra.TryGetValue(x.Id,out int t))x.Temp=t;}disks=d;disksAt=DateTime.Now;if(!closed)DrawDisks();}catch{disks=new DiskSense.Disk[0];disksAt=DateTime.Now;}finally{disksBusy=false;}}
 void DrawDisks(){
  var h=hardwareLive;if(h==null)return;h.Disks.Children.Clear();
  if(disks==null){h.Disks.Children.Add(Gap(Cap("Lendo os discos…"),10));return;}if(disks.Length==0)h.Disks.Children.Add(Gap(Cap("O Windows não informou os discos."),10));
  foreach(var d in disks){
   var temp=Num(d.Temp<0?"sem sensor":d.Temp+" °C",d.Temp<0?13:18,d.Temp<0?Soft:d.Temp>=65?Danger:d.Temp>=55?Amber:White);temp.Margin=M(12);
   h.Disks.Children.Add(Gap(Row(Stack(Txt(d.Name,14,White,true),Gap(Txt(d.Kind+(d.Size>0?"   ·   "+Math.Round(d.Size)+" GB":"")+"   ·   "+(d.Health<0?"saúde sem leitura":Health.Level(d.Health).ToLower(Logic.Pt)),12.5,d.Health==0||d.Health<0?Soft:Amber),1)),temp),12));
  }
  try{foreach(var v in DriveInfo.GetDrives())if(v.DriveType==DriveType.Fixed&&v.IsReady&&v.TotalSize>0){double used=100d*(v.TotalSize-v.AvailableFreeSpace)/v.TotalSize;h.Disks.Children.Add(Gap(Stack(Row(Txt(v.Name.TrimEnd('\\'),13,White,true),Num(Logic.F(v.AvailableFreeSpace/1073741824d," GB livres"),12.5,Soft)),Bar(used,used>90?Danger:Blue)),13));}}catch{}
 }
 void StartCpu(){
  if(testing||senseStarting)return;senseNote="";
  if(Ry.IsAdmin){var c=new CpuSense();if(c.Error!=""){senseNote=c.Error;c.Dispose();}else cpuDirect=c;PaintCpuAction();LiveHardware();return;}
  string token=Guid.NewGuid().ToString("N");
  try{
   using(var p=Process.Start(new ProcessStartInfo(SelfPath,"--sensores "+token+" "+Process.GetCurrentProcess().Id){UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden,WorkingDirectory=Environment.SystemDirectory})){}
   cpuToken=token;senseStarting=true;var w=new DispatcherTimer{Interval=TimeSpan.FromSeconds(12)};w.Tick+=(s,e)=>{w.Stop();if(senseStarting){senseStarting=false;cpuToken="";senseNote="O leitor não respondeu. Reinicie o PC e tente de novo.";PaintCpuAction();LiveHardware();}};w.Start();
  }catch(System.ComponentModel.Win32Exception){senseNote="Permissão recusada.";}
  PaintCpuAction();LiveHardware();
 }
 async void InstallCpu(){
  if(Blocked24()||!Ask("Temperatura do processador","O Windows só entrega essa temperatura a um driver. O Vértice pode instalar o PawnIO, um driver assinado e de código aberto usado por outros monitores, pelo WinGet.\n\nATENÇÃO: o anti-cheat do FACEIT bloqueia o PawnIO. Se você joga pelo FACEIT, não instale. Para tirar depois, use Instalados ou as Configurações do Windows.\n\nA placa de vídeo e os discos funcionam sem ele. Instalar?"))return;
  doing=true;senseNote="Instalando o PawnIO…";LiveHardware();
  try{
   await Task.Run(()=>{using(var p=Process.Start(new ProcessStartInfo(Setup.WingPath,"install --id namazso.PawnIO --exact --source winget --silent --accept-package-agreements --accept-source-agreements --disable-interactivity"){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Environment.SystemDirectory}))p.WaitForExit(240000);});
   senseNote=CpuSense.Installed?"":"A instalação não foi confirmada. Confira o WinGet em Instalar.";
  }catch{senseNote="O WinGet não respondeu. Confira em Instalar.";}
  finally{doing=false;}
  if(closed)return;PaintCpuAction();LiveHardware();if(senseNote==""&&page=="Hardware")StartCpu();
 }
}

// ---------- 2.5 • rede ----------
partial class Shell{
 int dnsTab;string dnsNote="";
 void NetPage(){
  Add(Switches(new[]{"Velocidade","Estabilidade","DNS","Ajustes"},dnsTab,k=>{dnsTab=k;dnsNote="";flips.Clear();optNote="";Go("Rede");}),0);
  speedLive=null;watchLive=null;var gap=new Border{Height=14};Add(gap,0);
  if(dnsTab==0)SpeedPage();else if(dnsTab==1)WatchPage();else if(dnsTab==2)DnsPage();else{Options("Rede");if(!rySaving&&ryState!=null)NetTools();}
 }

 // ---------- velocidade ----------
 sealed class SpeedLive{public TextBlock Down,Up,Lat,Jit,Loss,LatMore,JitMore,Phase;public Area DownArea,UpArea;public Border Fill;public Grid Bar;public StackPanel Grades,Server,Detail;public int Count=-1,Stage=-1;public string Who="";}
 SpeedLive speedLive;SpeedRun speed;readonly List<double> flowDown=new List<double>(),flowUp=new List<double>();bool showIp;
 static readonly string[] GradeNames={"Ruim","Fraca","Média","Boa","Ótima"},GradeColors={"FF8D97","FFB07F","FFD27F","8FE0A8","63E2BA"};
 static string Mb(double v)=>v<0?"—":v>=100?Math.Round(v).ToString("0",Logic.Pt):v.ToString(v>=10?"0.0":"0.00",Logic.Pt);
 static string MsT(double v)=>v<0?"—":v>=10?Math.Round(v)+" ms":v.ToString("0.0",Logic.Pt)+" ms";
 void SpeedPage(){
  if(speed==null){SpeedStart();SpeedPast();return;}
  var v=speedLive=new SpeedLive{Down=Num("—",46),Up=Num("—",46),Lat=Num("—",21),Jit=Num("—",21),Loss=Num("—",21),LatMore=Cap(" "),JitMore=Cap(" "),Phase=Txt("",13,Soft,true),DownArea=new Area(Blue,12){Height=78},UpArea=new Area(Violet,12){Height=78},Grades=new StackPanel(),Server=new StackPanel(),Detail=new StackPanel(),Fill=new Border{Background=B(Blue),CornerRadius=new CornerRadius(3),HorizontalAlignment=HorizontalAlignment.Left,Width=0}};
  FrameworkElement Flow(string icon,string name,TextBlock value,Area area,string color){var unit=Txt("Mbps",15,Soft,true);unit.VerticalAlignment=VerticalAlignment.Bottom;unit.Margin=M(8,0,0,8);return Stack(Horizontal(Sym(icon,color,16),Txt(name,14,Soft,true)),Gap(Horizontal(value,unit),2),Gap(area,8));}
  FrameworkElement Small(string name,TextBlock value,TextBlock more,string tip){var s=Stack(Txt(name,13,Soft,true),Gap(value,3),Gap(more,1));s.ToolTip=tip;s.Background=Brushes.Transparent;return s;}
  v.Bar=new Grid{Height=6};v.Bar.Children.Add(new Border{Background=B("1B2A42"),CornerRadius=new CornerRadius(3)});v.Bar.Children.Add(v.Fill);v.Bar.SizeChanged+=(a,b)=>LiveSpeed();
  var lossNote=Cap("de 100 pings, no melhor de 2 destinos");
  var buttons=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=M(16)};
  if(!speed.Done){buttons.Children.Add(Pill(speed.Paused?"play":"pause",speed.Paused?"Continuar":"Pausar",()=>{if(speed.Paused)speed.Resume();else speed.Pause();Again();}));buttons.Children.Add(Gap(Pill("x","Cancelar",()=>speed.Cancel()),0,0,0,8));}
  else buttons.Children.Add(Pill("history","Medir de novo",StartSpeed,true));
  var state=Stack(v.Phase,Gap(v.Bar,8));state.VerticalAlignment=VerticalAlignment.Center;
  var main=Box(Stack(Columns(Flow("arrow-down","Download",v.Down,v.DownArea,Blue),Flow("arrow-up","Upload",v.Up,v.UpArea,Violet)),Gap(Columns(Small("Latência",v.Lat,v.LatMore,"Tempo de ida e volta até a Cloudflare, com a internet parada. Embaixo, durante o download e durante o upload. Se subir muito, o jogo trava quando alguém baixa algo."),Small("Variação",v.Jit,v.JitMore,"Diferença média entre uma medição de latência e a seguinte. Quanto menor, mais estável."),Small("Perda de pacotes",v.Loss,lossNote,"Pings sem resposta. O site da Cloudflare mede com outro protocolo, então o número pode variar um pouco.")),20),Gap(Separator(),16),Gap(Row(state,buttons),14)),Card,20,14);
  var right=Stack(Box(v.Grades,Card,18,14),Gap(Box(v.Server,Card,18,14),12));
  if(narrow){Add(main,0);Add(right,12);}else Add(Split(2.25,1,main,right),0);
  if(speed.Done&&speed.Problem!="")Say(speed.Problem,Danger,12);if(speed.Done&&speed.Note!="")Say(speed.Note,Amber,12);
  Add(Box(v.Detail,Card,18,14),12);LiveSpeed();SpeedPast();
 }
 void SpeedStart(){
  var disc=new Grid{Width=176,Height=176};var ring=new Ring(Blue,3){Width=176,Height=176};ring.Show(1);disc.Children.Add(ring);
  var inside=Stack(Sym("play",Blue,38),Gap(Txt("INICIAR",15,White,true),8));foreach(FrameworkElement x in inside.Children){x.HorizontalAlignment=HorizontalAlignment.Center;if(x is Image)x.Margin=M(6,0,0);}inside.VerticalAlignment=VerticalAlignment.Center;disc.Children.Add(inside);
  var b=Btn(disc,StartSpeed,"0F2238",88);b.Padding=new Thickness(0);b.HorizontalAlignment=HorizontalAlignment.Center;System.Windows.Automation.AutomationProperties.SetName(b,"Iniciar teste de velocidade");
  var t=Txt("Mede download, upload, latência, variação e perda com os servidores da Cloudflare, no mesmo método do site deles.",14,White);var u=Txt("O volume depende da sua velocidade e pode passar de 1 GB em conexões muito rápidas. A Cloudflare vê o seu IP. Evite testar durante uma partida.",13,Soft);
  foreach(var x in new[]{t,u}){x.TextAlignment=TextAlignment.Center;x.MaxWidth=520;x.HorizontalAlignment=HorizontalAlignment.Center;}
  Add(Box(Stack(b,Gap(t,22),Gap(u,6)),Card,34,14),0);
 }
 void SpeedPast(){
  if(speed!=null&&!speed.Done)return;var past=testing&&demoPast!=null?demoPast:SpeedRun.History();if(past.Length==0)return;
  var g=new Grid();double[] w={1.5,1,1,1,1,1,1.4};foreach(var x in w)g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(x,GridUnitType.Star)});
  int row=0;void Line(bool head,params string[] cells){g.RowDefinitions.Add(new RowDefinition());if(row>0){var s=Separator();s.VerticalAlignment=VerticalAlignment.Top;Grid.SetColumnSpan(s,7);Attach(g,s,0,row);}for(int i=0;i<cells.Length;i++){var t=Num(cells[i],head?12.5:13.5,head?Soft:i==0||i==6?"B9CAE2":White);t.Margin=M(0,9,0,9);Attach(g,t,i,row);}row++;}
  Line(true,"Quando","Download","Upload","Latência","Variação","Perda","Servidor");
  foreach(var p in past)Line(false,p.When.ToString("dd/MM HH:mm"),Mb(p.Down),Mb(p.Up),MsT(p.Latency),MsT(p.Jitter),p.Loss<0?"—":Logic.F(p.Loss,"%"),p.City==""?"—":p.City);
  Add(Box(Stack(H("Últimos testes"),Gap(g,6)),Card,18,14),12);
 }
 async void StartSpeed(){
  if(testing||speed!=null&&!speed.Done)return;
  flowDown.Clear();flowUp.Clear();var run=speed=new SpeedRun();if(page=="Rede"&&dnsTab==0)Go("Rede");
  var clock=new DispatcherTimer(DispatcherPriority.Normal){Interval=TimeSpan.FromMilliseconds(150)};long d=0,u=0;double last=0;var w=Stopwatch.StartNew();
  clock.Tick+=(s,e)=>{
   double now=w.Elapsed.TotalSeconds,dt=now-last;last=now;if(dt<=0)return;long nd=run.MovedDown,nu=run.MovedUp;
   if(run.Active==1||nd>d)Flow25(flowDown,(nd-d)*8/1e6/dt);if(run.Active==2||nu>u)Flow25(flowUp,(nu-u)*8/1e6/dt);d=nd;u=nu;LiveSpeed();};
  clock.Start();
  try{await Task.Factory.StartNew(run.Run,TaskCreationOptions.LongRunning);}finally{clock.Stop();}
  if(run.Problem==""||run.Down>0&&run.Up>0&&run.Phase!="Cancelado")try{run.Save();}catch{}
  if(run.Phase=="Cancelado"&&speed==run)speed=null;
  if(!closed&&page=="Rede"&&dnsTab==0)Go("Rede");
 }
 // Média curta: o gráfico mostra o ritmo sem serrilhar a cada bloco.
 static void Flow25(List<double> v,double x){if(v.Count>0)x=v[v.Count-1]*.55+x*.45;v.Add(x);if(v.Count>400)v.RemoveAt(0);}
 static double[] Thin(List<double> v,int n){if(v.Count<=n)return v.ToArray();return Enumerable.Range(0,n).Select(i=>v.Skip(i*v.Count/n).Take(Math.Max(1,(i+1)*v.Count/n-i*v.Count/n)).Average()).ToArray();}
 FrameworkElement Grade(string icon,string name,int level){
  var steps=new StackPanel{Orientation=Orientation.Horizontal};for(int i=0;i<5;i++)steps.Children.Add(new Border{Width=17,Height=7,CornerRadius=new CornerRadius(2),Margin=M(0,0,3),Background=B(i<=level?GradeColors[level]:"22324C")});
  var word=Txt(level<0?"—":GradeNames[level],13.5,level<0?Soft:GradeColors[level],true);word.Width=52;word.TextAlignment=TextAlignment.Right;return Row(Horizontal(Sym(icon,Soft,17),Txt(name,14)),Horizontal(steps,word));
 }
 void LiveSpeed(){
  var v=speedLive;var r=speed;if(v==null||r==null)return;
  double down=r.Down,up=r.Up;
  // Durante a transferência mostra o ritmo do momento; fora dela, o resultado.
  v.Down.Text=Mb(r.Active==1&&flowDown.Count>0?flowDown[flowDown.Count-1]:down);v.Up.Text=Mb(r.Active==2&&flowUp.Count>0?flowUp[flowUp.Count-1]:up);
  var a=Thin(flowDown,90);var b=Thin(flowUp,90);v.DownArea.Show(a,a.Length==0?1:Math.Max(1,a.Max()*1.1));v.UpArea.Show(b,b.Length==0?1:Math.Max(1,b.Max()*1.1));
  v.Lat.Text=MsT(r.Latency);v.Jit.Text=MsT(r.Jitter);v.Loss.Text=r.Loss<0?(r.Done?"Sem resposta":"—"):Logic.F(r.Loss,"%");
  v.LatMore.Text=r.LatencyDown<0&&r.LatencyUp<0?" ":"↓ "+MsT(r.LatencyDown)+"    ↑ "+MsT(r.LatencyUp);v.JitMore.Text=r.JitterDown<0&&r.JitterUp<0?" ":"↓ "+MsT(r.JitterDown)+"    ↑ "+MsT(r.JitterUp);
  v.Phase.Text=r.Done?r.Phase=="Concluído"?"Concluído às "+r.When.ToString("HH:mm"):r.Phase:r.Paused?"Pausado":r.Phase;v.Phase.Foreground=B(r.Done?r.Problem==""?Mint:Danger:White);
  v.Fill.Width=Math.Max(0,v.Bar.ActualWidth*(r.Done&&r.Problem==""?1:r.Progress));
  string who=r.City+r.Ip+showIp;if(v.Who!=who||v.Server.Children.Count==0){
   v.Who=who;v.Server.Children.Clear();v.Server.Children.Add(H("Conexão"));
   void Fact2(string k,FrameworkElement val){v.Server.Children.Add(Gap(Row(Cap(k),val),9));}
   TextBlock Val(string s){var t=Txt(s==""?"—":s,13.5,White,true);t.TextAlignment=TextAlignment.Right;t.MaxWidth=190;return t;}
   Fact2("Servidor",Val(r.City==""?r.Colo:r.City+" ("+r.Colo+")"));Fact2("Sua operadora",Val(r.Network));Fact2("Protocolo",Val(r.Family));
   var ip=Btn(Txt(r.Ip==""?"—":showIp?r.Ip:"Mostrar",13.5,showIp?White:"89BEFF",true),()=>{showIp=!showIp;LiveSpeed();},"Transparent",6);ip.Padding=M(6,1,0,1);Fact2("Seu IP",ip);
  }
  int stage=r.Done?1:0;var all=r.Samples;
  if(v.Stage!=stage||v.Grades.Children.Count==0){
   v.Stage=stage;v.Grades.Children.Clear();var s=r.Done&&r.Latency>=0?r.Score:new[]{-1,-1,-1};v.Grades.Children.Add(H("Qualidade para"));
   v.Grades.Children.Add(Gap(Grade("video","Streaming",s[0]),13));v.Grades.Children.Add(Gap(Grade("gamepad-2","Jogos",s[1]),12));v.Grades.Children.Add(Gap(Grade("mic","Chamadas",s[2]),12));
  }
  if(v.Count==all.Length)return;v.Count=all.Length;v.Detail.Children.Clear();v.Detail.Children.Add(Row(H("Medições"),Cap("cada ponto é um arquivo, o traço claro é o percentil 90")));
  FrameworkElement Sizes(bool dn){
   var s=new StackPanel();s.Children.Add(Txt(dn?"Download":"Upload",13,dn?Blue:Violet,true));var mine=all.Where(x=>x.Down==dn).ToArray();double top=mine.Length==0?1:mine.Max(x=>x.Mbps)*1.05;
   foreach(var g in mine.GroupBy(x=>x.Bytes).OrderBy(x=>x.Key)){
    var vals=g.Select(x=>x.Mbps).ToArray();var line=new Grid();foreach(var c in new[]{new GridLength(62),new GridLength(1,GridUnitType.Star),new GridLength(92)})line.ColumnDefinitions.Add(new ColumnDefinition{Width=c});
    Attach(line,Num(SpeedRun.Size(g.Key),12.5,Soft),0,0);Attach(line,new Strip25(vals,top,dn?Blue:Violet),1,0);var m=Num(Mb(SpeedRun.Percentile(vals,.5))+" Mbps",12.5);m.TextAlignment=TextAlignment.Right;Attach(line,m,2,0);s.Children.Add(Gap(line,7));
   }
   if(mine.Length==0)s.Children.Add(Gap(Cap("Aguardando…"),7));return s;
  }
  var two=Columns(Sizes(true),Sizes(false));two.ColumnDefinitions[1].Width=new GridLength(34);v.Detail.Children.Add(Gap(two,12));
 }

 // ---------- estabilidade ----------
 sealed class WatchLive{public TextBlock Title,Note;public Border Box;public Image Sign;public readonly List<TextBlock[]> Words=new List<TextBlock[]>();public readonly List<Area> Areas=new List<Area>();}
 WatchLive watchLive;PingWatch watch25;string gameHost="",watchNote="";bool watchBusy;
 readonly DispatcherTimer watchClock=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};bool watchReady;
 void WatchPage(){
  bool on=watch25!=null&&watch25.On;var v=watchLive=new WatchLive();
  v.Title=Txt("",17,White,true);v.Note=Txt("",13.5,Soft);v.Sign=Sym("activity",Blue,24);
  var head=new DockPanel();head.Children.Add(v.Sign);head.Children.Add(Gap(Stack(v.Title,Gap(v.Note,2)),0,14,0,6));
  Add(v.Box=Box(Row(head,on?Pill("pause","Parar",StopWatch25):Pill("play","Começar",StartWatch25,true)),"10233A",18,14),0);Say(watchNote,Amber,12);
  if(!on){
   FrameworkElement box;Find("Opcional: endereço do servidor do jogo, como 104.160.152.3 ou play.exemplo.com",gameHost,t=>gameHost=t.Trim(),out box);Add(box,12);
   Info("Deixe rodando enquanto joga. Se o jogo travar, volte aqui: o gráfico guarda os últimos dois minutos e mostra de que lado foi a falha. Cada traço vermelho é um ping sem resposta.");
  }
  if(watch25!=null)foreach(var lane in watch25.Lanes){
   var ms=Num("—",26);var more=Cap(" ");var area=new Area(v.Areas.Count==0?Mint:v.Areas.Count==1?Blue:Violet,PingWatch.Keep,true){Height=64};v.Words.Add(new[]{ms,more});v.Areas.Add(area);
   var left=Stack(Txt(lane.Name,14.5,White,true),Gap(Cap(lane.Note),1),Gap(ms,8),Gap(more,1));left.Width=narrow?190:230;var d=new DockPanel();d.Children.Add(left);area.VerticalAlignment=VerticalAlignment.Bottom;d.Children.Add(area);Add(Box(d,Card,16,12),12);
  }
  LiveWatch();
 }
 async void StartWatch25(){
  if(testing||watchBusy)return;watchBusy=true;watchNote="";
  try{
   var w=new PingWatch{Since=DateTime.Now};var router=await Task.Run(()=>SystemData.Router());
   if(router!=null)w.Lanes.Add(new PingWatch.Lane{Name="Até o roteador",Note=router.ToString(),Ip=router});else watchNote="Nenhum roteador encontrado. Mostrando só a internet.";
   w.Lanes.Add(new PingWatch.Lane{Name="Até a internet",Note="Cloudflare, 1.1.1.1",Ip=IPAddress.Parse("1.1.1.1")});
   if(gameHost!=""){string host=gameHost;IPAddress ip=null;try{ip=await Task.Run(()=>Dns.GetHostAddresses(host).OrderBy(a=>a.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork?0:1).FirstOrDefault());}catch{}if(ip==null)watchNote="O endereço “"+host+"” não foi encontrado.";else w.Lanes.Add(new PingWatch.Lane{Name="Até o jogo",Note=host,Ip=ip});}
   else w.Lanes.Add(new PingWatch.Lane{Name="Segunda referência",Note="Google, 8.8.8.8",Ip=IPAddress.Parse("8.8.8.8")});
   w.On=true;watch25=w;if(!watchReady){watchReady=true;watchClock.Tick+=async(s,e)=>{var x=watch25;if(x==null||!x.On||watchBusy)return;watchBusy=true;try{await x.Tick();}catch{}finally{watchBusy=false;}if(!closed)LiveWatch();};}watchClock.Start();
  }finally{watchBusy=false;}
  if(!closed&&page=="Rede"&&dnsTab==1)Go("Rede");
 }
 void StopWatch25(){if(watch25!=null)watch25.On=false;watchClock.Stop();Again();}
 void LiveWatch(){
  var v=watchLive;if(v==null)return;var w=watch25;
  if(w==null){v.Title.Text="Sua conexão aguenta o jogo?";v.Note.Text="Mede o ping a cada segundo e diz se o problema está na sua casa ou na operadora.";return;}
  bool home=w.Lanes.Count>2||w.Lanes[0].Name.Contains("roteador");var local=home?w.Lanes[0].Data:new List<int>();var outside=w.Lanes[home?1:0].Data;int k=PingWatch.Verdict(local,outside);
  string[] titles={"Medindo…","Conexão estável","A falha está dentro de casa","A falha está depois do roteador","Sem resposta da internet"},notes={"Preciso de alguns segundos para comparar.","Sem perdas e com ping constante. Se o jogo travar, a causa provável não é a sua internet.","O ping até o roteador falha ou oscila. Use cabo no lugar do Wi-Fi, troque a porta ou reinicie o roteador.","Sua rede local está bem. O ping piora no caminho da operadora. Guarde este resultado para abrir um chamado.","Nenhum ping voltou. A rede pode estar bloqueando este tipo de teste ou a internet caiu."},colors={Blue,Mint,Amber,Amber,Danger};
  v.Title.Text=titles[k];v.Note.Text=notes[k];v.Title.Foreground=B(k==0?White:colors[k]);v.Sign.Source=Sym(k==1?"circle-check":k==0?"activity":"info",colors[k],24).Source;
  double top=Math.Max(20,w.Lanes.SelectMany(x=>x.Data).DefaultIfEmpty(0).Max()*1.15);
  for(int i=0;i<w.Lanes.Count&&i<v.Areas.Count;i++){
   var d=w.Lanes[i].Data;int last=d.Count==0?-9:d[d.Count-1];v.Words[i][0].Text=last>=0?last+" ms":last==-1?"perdeu":last==-9?"—":"bloqueado";v.Words[i][0].Foreground=B(last==-1?Danger:White);
   v.Words[i][1].Text=d.Count==0?" ":"média "+MsT(PingWatch.Mean(d))+"   ·   variação "+MsT(PingWatch.Jitter(d))+"\nperda "+Logic.F(PingWatch.Loss(d),"%")+" em "+d.Count+" s";v.Areas[i].Show(d.Select(x=>(double)x),top);
  }
 }

 // ---------- DNS ----------
 static readonly string[] DnsAbout={"O que o roteador ou a operadora indicar","Rápido e com pouca coleta","O mais conhecido","Bloqueia sites maliciosos","Da Cisco, com filtros opcionais","Bloqueia anúncios e rastreadores","Bloqueia adulto e redes mistas","Bloqueia conteúdo adulto","Bloqueia golpes e vírus","1.1.1.1 que bloqueia vírus","1.1.1.1 que bloqueia vírus e adulto"};
 int dnsIndex;double[] dnsMs;bool dnsRacing;
 void DnsPage(){
  Say(dnsNote);if(doing){Add(Box(Txt("Esperando o Windows confirmar a troca…",14,Soft)),dnsNote==""?0:10);return;}
  var nics=NetChange.Interfaces();bool sample=testing&&demoPast!=null;if(nics.Length==0&&!sample){Add(Box(Row(Txt("Nenhuma placa de rede com IPv4 encontrada.",14,Soft),Pill("history","Procurar de novo",Again))),0);return;}
  if(dnsIndex>=nics.Length)dnsIndex=0;if(nics.Length>1){Add(Switches(nics.Select(z=>z.Name).ToArray(),dnsIndex,k=>{dnsIndex=k;dnsNote="";Again();}),dnsNote==""?0:10);Add(new Border{Height=12},0);}
  var nic=nics.Length==0?null:nics[dnsIndex];string place=nic?.Name??"Ethernet";var id=nic==null?Guid.Empty:Guid.Parse(nic.Id);var old=nic==null?"1.1.1.1,1.0.0.1":NetChange.Read(id);string used=nic==null?"1.1.1.1, 1.0.0.1":"";bool up=nic==null||nic.OperationalStatus==OperationalStatus.Up;
  if(nic!=null)try{used=string.Join(", ",nic.GetIPProperties().DnsAddresses.Where(x=>x.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork));}catch{}
  string[] saved=null;try{saved=NetChange.Backup(id);}catch{}
  int now=Array.IndexOf(NetChange.Servers,old);string name=old==null?"Sem leitura":now>=0?NetChange.Names[now]:"Personalizado";
  var tools=new StackPanel{Orientation=Orientation.Horizontal};if(saved!=null&&saved[1]!=old)tools.Children.Add(Gap(Pill("undo-2","Voltar ao original",()=>ChangeDns(id,old,saved[1])),0,8));
  tools.Children.Add(Enable(Pill("gauge",dnsRacing?"Medindo…":"Medir agora",RaceDns,true),!dnsRacing));
  Add(Box(Row(Stack(Cap("Em uso em "+place),Gap(Txt(name,19,White,true),2),Gap(Cap(used==""?"Sem endereço informado":used),2)),tools),Card,18,14),0);
  double best=dnsMs==null?-1:dnsMs.Where(x=>x>=0).DefaultIfEmpty(-1).Min(),worst=dnsMs==null?1:Math.Max(1,dnsMs.Max());
  var list=new StackPanel();
  foreach(int j in Enumerable.Range(0,NetChange.Names.Length).OrderBy(x=>dnsMs==null||x==0?-1:dnsMs[x]<0?9999:dnsMs[x])){
   int k=j;double ms=dnsMs==null?-1:dnsMs[k];if(list.Children.Count>0)list.Children.Add(Separator());
   var words=Stack(Horizontal(Gap(Txt(NetChange.Names[k],14.5,White,true),0,9),k==now?Chip("Em uso",Mint):k>0&&ms>=0&&ms==best?(UIElement)Chip("Mais rápido agora",Blue):new Border()),Gap(Cap(DnsAbout[k]+(k==0?"":"   ·   "+NetChange.Servers[k].Split(',')[0])),2));
   var speedBar=new StackPanel{Width=narrow?90:170,VerticalAlignment=VerticalAlignment.Center,Margin=M(0,0,18)};if(dnsMs!=null&&k>0){var t=Num(ms<0?"não respondeu":MsT(ms),13,ms<0?Soft:White);t.HorizontalAlignment=HorizontalAlignment.Right;speedBar.Children.Add(t);if(ms>=0)speedBar.Children.Add(Bar(Math.Max(3,100*ms/worst),ms==best?Mint:Blue));}
   var use=Enable(Pill(k==now?"check":"shield-check",k==now?"Em uso":"Usar",()=>ChangeDns(id,old,NetChange.Servers[k])),k!=now&&old!=null&&up);use.Width=112;
   list.Children.Add(new Border{Child=Row(words,Horizontal(speedBar,use)),Padding=M(16,10,12,10)});
  }
  Add(Box(list,Card,0,12),12);
  Info("DNS mais rápido abre sites um pouco antes, mas não baixa o ping dentro do jogo. A troca vale para IPv4. O DNS seguro do navegador, se estiver ligado, tem escolha própria.");
 }
 async void RaceDns(){
  if(testing||dnsRacing)return;dnsRacing=true;Again();
  try{dnsMs=await Task.Run(()=>NetChange.Servers.AsParallel().AsOrdered().WithDegreeOfParallelism(4).Select(s=>s==""?-1:DnsRace.Score(s.Split(',')[0])).ToArray());dnsNote=dnsMs.All(x=>x<0)?"Nenhum servidor respondeu. A rede pode estar bloqueando consultas DNS diretas.":"";}
  catch{dnsNote="A medição não terminou. Tente de novo.";}finally{dnsRacing=false;}
  if(!closed&&page=="Rede"&&dnsTab==2)Again();
 }
 // A cópia guarda sempre o DNS original, mesmo trocando várias vezes seguidas.
 async void ChangeDns(Guid id,string old,string desired){
  if(Blocked24()||speed!=null&&!speed.Done){Notice("DNS","Espere a operação atual ou o teste de velocidade terminar.");return;}
  if(!Ask("Trocar DNS",NetChange.Show(old)+"\n→  "+NetChange.Show(desired)+"\n\nO DNS original fica guardado. O Windows pedirá permissão."))return;
  doing=true;dnsNote="";Again();
  try{
   if(NetChange.Read(id)!=old)throw new InvalidDataException();
   string[] s=null;try{s=NetChange.Backup(id);}catch{}string first=s==null?old:s[1];bool undo=desired==first;
   string f=NetChange.FileFor(id);if(File.Exists(f)&&!undo)ArchiveDns(id);if(!undo)NetChange.Save(id,first,desired);
   int code=await RunTool(Tool(SelfPath,"--dns-v2 "+id.ToString("N")+" "+(old==""?"auto":old)+" "+(desired==""?"auto":desired),true));
   for(int n=0;code==0&&n<12&&NetChange.Read(id)!=desired;n++)await Task.Delay(300);
   if(code==0&&NetChange.Read(id)==desired){if(undo&&File.Exists(f))ArchiveDns(id);await Task.Run(()=>Ry.Exec("ipconfig.exe","/flushdns"));dnsNote="DNS trocado e conferido: "+NetChange.Show(desired)+".";}
   else dnsNote="O Windows não confirmou a troca. O DNS continua "+NetChange.Show(NetChange.Read(id))+".";
  }catch(System.ComponentModel.Win32Exception){dnsNote="Permissão recusada. Nada mudou.";}catch{dnsNote="Não foi possível trocar. O DNS pode ter mudado fora do Vértice. Confira e tente de novo.";}
  finally{doing=false;if(!closed&&page=="Rede")Again();}
 }
 SpeedRun.Past[] demoPast;
}

// ---------- 2.5 • páginas do Windows ----------
partial class Shell{
 static Button Btn(object label,Action action,string bg="Transparent",int radius=10,double fs=15){
  string fill=bg=="54DDFF"?"43C6FF":bg;
  var b=new Button{Content=label,Background=fill=="Transparent"?Brushes.Transparent:B(fill),Foreground=B(White),FontSize=fs,FontWeight=FontWeights.SemiBold,Cursor=Cursors.Hand,Padding=M(14,10,14,10),VerticalContentAlignment=VerticalAlignment.Center,FocusVisualStyle=null};
  if(buttonTemplates==null)buttonTemplates=new Dictionary<int,ControlTemplate>();
  if(!buttonTemplates.TryGetValue(radius,out var template)){
   var edge=new FrameworkElementFactory(typeof(Border)){Name="Edge"};edge.SetValue(Border.CornerRadiusProperty,new CornerRadius(radius));edge.SetValue(Border.BorderThicknessProperty,new Thickness(1.5));edge.SetValue(Border.BorderBrushProperty,Brushes.Transparent);
   edge.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));edge.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Control.PaddingProperty));
   var cp=new FrameworkElementFactory(typeof(ContentPresenter));cp.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);cp.SetValue(FrameworkElement.HorizontalAlignmentProperty,new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));edge.AppendChild(cp);
   template=new ControlTemplate(typeof(Button)){VisualTree=edge};
   var focus=new Trigger{Property=UIElement.IsKeyboardFocusedProperty,Value=true};focus.Setters.Add(new Setter(Border.BorderBrushProperty,B("B9F1FF"),"Edge"));template.Triggers.Add(focus);
   var press=new Trigger{Property=System.Windows.Controls.Primitives.ButtonBase.IsPressedProperty,Value=true};press.Setters.Add(new Setter(UIElement.OpacityProperty,.72,"Edge"));template.Triggers.Add(press);buttonTemplates.Add(radius,template);
  }
  b.Template=template;Brush normal=b.Background;var over=B(fill=="43C6FF"?"7AD9FF":fill=="Transparent"?"16243A":fill=="22406B"?"284A7A":"243A5C");
  b.MouseEnter+=(s,e)=>b.Background=over;b.MouseLeave+=(s,e)=>b.Background=normal;b.Click+=(s,e)=>action();return b;
 }
 static Button Check(bool on,string name,Action act){
  var mark=Sym("check",on?"041225":"0F1827",15);mark.Margin=new Thickness(0);mark.Visibility=on?Visibility.Visible:Visibility.Hidden;
  var b=Btn(new Border{Width=22,Height=22,CornerRadius=new CornerRadius(6),Background=B(on?"43C6FF":"0B1424"),BorderBrush=B(on?"43C6FF":"4A6288"),BorderThickness=new Thickness(1.5),Child=mark},act,"Transparent",9);b.Padding=new Thickness(7);b.VerticalAlignment=VerticalAlignment.Center;
  System.Windows.Automation.AutomationProperties.SetName(b,name+(on?", selecionado":", não selecionado"));return b;
 }

 void Fixed(UIElement view){var b=Box(view,"12233B",13,12);b.BorderBrush=B("284468");b.Margin=M(body.Margin.Left,8,body.Margin.Right+12,14);b.MaxWidth=1240;fixedActions.Children.Add(b);}

 // ---------- inicialização ----------
 void Startups(){
  Say(startNote);var card=new StackPanel();int total=0,active=0;
  void RowFor(RegistryKey root,string area,string name,string where){
   bool on=Ry.BootOn(root,area,name);total++;if(on)active++;if(card.Children.Count>0)card.Children.Add(Separator());
   var f=new Flip(name,on);f.IsEnabled=!rySaving;f.Click+=(s,e)=>BootRun(root,area,name,!on);
   card.Children.Add(new Border{Child=Row(Stack(Txt(name,14.5,White,true),Gap(Cap(where),2)),f),Padding=M(16,11,14,11)});
  }
  foreach(var a in new[]{new{r=Registry.CurrentUser,k=@"Software\Microsoft\Windows\CurrentVersion\Run",area="Run",t="Sua conta"},new{r=Registry.LocalMachine,k=@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run",area="Run",t="Todos os usuários, pede permissão"},new{r=Registry.LocalMachine,k=@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run",area="Run32",t="Todos os usuários, pede permissão"}})
   try{using(var k=a.r.OpenSubKey(a.k))foreach(var name in (k?.GetValueNames()??new string[0]).Where(StartupEntry.Valid).OrderBy(x=>x))RowFor(a.r,a.area,name,a.t);}catch{}
  foreach(var a in new[]{new{d=Environment.SpecialFolder.Startup,root=Registry.CurrentUser,t="Sua pasta Inicializar"},new{d=Environment.SpecialFolder.CommonStartup,root=Registry.LocalMachine,t="Pasta de todos, pede permissão"}})
   try{foreach(var file in Directory.GetFiles(Environment.GetFolderPath(a.d)).Select(Path.GetFileName).Where(x=>!x.Equals("desktop.ini",StringComparison.OrdinalIgnoreCase)))RowFor(a.root,"StartupFolder",file,a.t);}catch{}
  Add(Row(Txt(active+" de "+total+" abrem ao ligar o PC",15,White,true),Horizontal(Pill("package-open","Adicionar programa",AddStartup),Gap(Pill("history","Atualizar",Again),0,0,0,8))),startNote==""?0:12);
  if(total==0)card.Children.Add(Gap(Txt("Nenhum programa registrado.",14,Soft),14,0,14,16));Add(Box(card,Card,0,12),12);
  Info("Desligar só impede que o programa abra sozinho. Ele continua instalado. Deixe ligados os drivers de áudio, mouse e vídeo que você usa.");
 }

 // ---------- processos ----------
 void Processes(){
  if(processes==null){Add(Box(Txt("Medindo o uso de cada programa…",14,Soft)),0);if(!testing)SampleProcesses();return;}
  FrameworkElement box;Action show=null;Find("Buscar por nome ou número",procFilter,t=>{procFilter=t;show();},out box);
  var line=new Grid();line.ColumnDefinitions.Add(new ColumnDefinition());line.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});line.Children.Add(box);var order=Switches(new[]{"Processador","Memória","Nome"},procOrder,i=>{procOrder=i;Again();});order.Margin=M(10);Attach(line,order,1,0);Add(line,0);
  Add(Row(Cap(processes.Count+" processos, medidos às "+sampled),Light("Medir de novo",()=>{processes=null;Go(page);})),8);
  var list=new StackPanel();Add(Box(list,Card,0,12),4);
  show=()=>{
   list.Children.Clear();
   var groups=processes.GroupBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).Where(g=>Includes(g.Key,procFilter)||g.Any(r=>r.Id.ToString()==procFilter)).Select(g=>new{Name=g.Key,Mem=g.Sum(x=>x.Mem)/1048576d,Cpu=g.All(x=>x.Cpu>=0)?Math.Min(100,g.Sum(x=>x.Cpu)):-1,Rows=g.OrderByDescending(x=>x.Mem).ToList()}).OrderByDescending(x=>procOrder==0?x.Cpu:procOrder==1?x.Mem:0).ThenBy(x=>x.Name).ToArray();
   foreach(var g in groups.Take(80)){
    if(list.Children.Count>0)list.Children.Add(Separator());
    var ids=Num(string.Join("\n",g.Rows.Select(r=>"Processo "+r.Id+"     "+Logic.F(r.Cpu,"%")+"     "+Logic.F(r.Mem/1048576d," MB"))),12.5,Soft);ids.Visibility=Visibility.Collapsed;
    var chip=Btn(Txt(g.Name+(g.Rows.Count>1?"   ×"+g.Rows.Count:""),14,White,true),()=>ids.Visibility=ids.IsVisible?Visibility.Collapsed:Visibility.Visible,"Transparent",7);chip.HorizontalContentAlignment=HorizontalAlignment.Left;chip.Padding=M(8,6,8,6);chip.ToolTip="Ver cada processo";
    var cpu=Num(Logic.F(g.Cpu,"%"),13.5,g.Cpu>=20?Amber:White);cpu.Width=70;cpu.TextAlignment=TextAlignment.Right;var mem=Num(g.Mem>=1024?Logic.F(g.Mem/1024," GB"):Math.Round(g.Mem)+" MB",13.5,g.Mem>=2048?Amber:Soft);mem.Width=92;mem.TextAlignment=TextAlignment.Right;
    string target=g.Name;var end=Enable(Light("Encerrar",()=>KillGroup(target)),CanKill(target));if(!CanKill(target)){end.Opacity=.35;end.ToolTip="Essencial para o Windows";}end.Margin=M(12);
    list.Children.Add(new Border{Child=Row(chip,Horizontal(cpu,mem,end)),Padding=M(8,3,8,3)});list.Children.Add(Gap(ids,0,0,8,17));
   }
   if(groups.Length==0)list.Children.Add(Gap(Txt("Nenhum processo com esse nome.",14,Soft),14,0,14,16));
  };show();
  SettingsRow("Monitor de Recursos","Disco e rede de cada programa, na ferramenta do Windows.","activity",()=>OpenLocal("resmon.exe"));
 }
 void SettingsRow(string title,string note,string icon,Action open)=>Add(ItemRow(title,note,Light("Abrir",open),icon),12);

 // ---------- serviços ----------
 static readonly Dictionary<string,string> ServiceHints=ServiceCare.List.ToDictionary(x=>x.Id,x=>x.Note);
 void AllServices(){
  Say(careNote);if(rySaving){Add(Box(Txt("Aguardando o Windows…",14,Soft)),careNote==""?0:10);return;}
  if(svcList==null){Add(Box(Txt("Lendo os serviços…",14,Soft)),0);if(!testing)SvcLoad();return;}
  Add(Switches(new[]{"Dispensáveis","Em execução","Automáticos","Manuais","Desativados","Todos"},svcShow,k=>{svcShow=k;Go(page);}),careNote==""?0:12);
  FrameworkElement box;Action show=null;Find("Buscar serviço",svcFind,t=>{svcFind=t;show();},out box);Add(box,12);var holder=new StackPanel();Add(holder,6);
  show=()=>{
   holder.Children.Clear();Func<Svc,bool> pass=x=>svcShow==0?ServiceHints.ContainsKey(x.Id):svcShow==1?x.On:svcShow==2?x.Mode==2||x.Mode==12:svcShow==3?x.Mode==3:svcShow!=4||x.Mode==4;
   var hits=svcList.Where(x=>pass(x)&&Includes(x.Name+" "+x.Id,svcFind)).ToArray();
   holder.Children.Add(Gap(Row(Cap(svcShow==0?"Serviços que muita gente não usa. Em Manual, só iniciam quando um programa pede.":hits.Length+" serviços"+(hits.Length>60?", mostrando os primeiros 60":"")),Light("Atualizar",()=>{svcList=null;Go(page);})),0,0,4));
   var card=new StackPanel();
   foreach(var item in hits.Take(60)){
    var x=item;bool can=Ry.CanService(x.Id);if(card.Children.Count>0)card.Children.Add(Separator());FrameworkElement act;string hint;ServiceHints.TryGetValue(x.Id,out hint);
    if(!can)act=Chip("Protegido",Mint);
    else{
     var w=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
     if(Ry.HasBackup("svc "+x.Id))w.Children.Add(Light("Desfazer",()=>SvcRun(x,"undo")));
     if(x.Mode!=4)w.Children.Add(Light(x.On?"Parar":"Iniciar",()=>SvcRun(x,x.On?"stop":"start")));
     int at=x.Mode==4?2:x.Mode==3?1:0;w.Children.Add(Gap(Switches(new[]{"Auto","Manual","Desligado"},at,k=>{if(k!=at)SvcRun(x,new[]{"2","3","4"}[k]);}),0,0,0,8));act=w;
    }
    card.Children.Add(new Border{Child=Row(Stack(Txt(x.Name,14.5,White,true),Gap(Cap((x.On?"Em execução":"Parado")+"   ·   "+x.Id+(hint==null?"":"\n"+hint)),2)),act),Padding=M(16,10,12,10)});
   }
   if(hits.Length==0)card.Children.Add(Gap(Txt("Nenhum serviço aqui.",14,Soft),14,0,14,16));holder.Children.Add(Box(card,Card,0,12));
  };show();
  Info("Vale para o PC inteiro. O modo anterior fica guardado e volta em Desfazer.");
 }

 // ---------- políticas ----------
 void PolicyPanel(){
  Say(polNote);if(rySaving){Add(Box(Txt("Aguardando o Windows…",14,Soft)),polNote==""?0:10);return;}
  string sid=Ry.Sid;var found=Enumerable.Range(0,Ry.Policies.Length).Select(i=>new{i,p=Ry.Policies[i],v=Ry.PolicyValue(Ry.Policies[i],sid)}).Where(z=>z.v!=null).ToArray();
  var back=Enumerable.Range(0,Ry.Policies.Length).Where(i=>Ry.HasBackup("pol "+i)&&found.All(z=>z.i!=i)).ToArray();
  Add(Box(Row(Stack(Txt(found.Length==0?"Nenhuma trava ativa":found.Length+(found.Length==1?" trava ativa":" travas ativas"),17,White,true),Gap(Txt("É o que faz o Windows dizer “gerenciado pela sua organização”. Os ajustes do Vértice também criam algumas. Para desfazer um deles, desligue na página em que você ligou.",13,Soft),3)),Gap(Pill("history","Atualizar",Again),0,0,0,16)),Card,18,12),polNote==""?0:12);
  void List(string title,IEnumerable<FrameworkElement> rows){var s=new StackPanel();foreach(var r in rows){if(s.Children.Count>0)s.Children.Add(Separator());s.Children.Add(new Border{Child=r,Padding=M(16,10,10,10)});}Add(H(title),20);Add(Box(s,Card,0,12),9);}
  foreach(var g in found.GroupBy(z=>z.p.Group))List(g.Key,g.Select(z=>(FrameworkElement)Row(Stack(Txt(z.p.Title,14.5,White,true),Gap(Cap(z.p.Name+" = "+z.v+"   ·   "+(z.p.Hive=="M"?"PC inteiro":"Sua conta")),2)),Light("Remover",()=>PolicyRun("pol",z.i,z.p)))));
  if(back.Length>0)List("Removidas pelo Vértice",back.Select(k=>(FrameworkElement)Row(Stack(Txt(Ry.Policies[k].Title,14.5,White,true),Gap(Cap(Ry.Policies[k].Name),2)),Light("Devolver",()=>PolicyRun("polback",k,Ry.Policies[k])))));
 }

 // ---------- programas ----------
 void QuickPicks(){
  string[] names={"Jogos","Essenciais","Medição","Extras"},symbols={"gamepad-2","package","gauge","blocks"};var tiles=new List<FrameworkElement>();
  for(int i=0;i<4;i++){
   int k=i;var missing=InstallGuide.Pick(k,snap.apps);int left=missing.Count(p=>!chosen.Contains(p));
   var words=Stack(Horizontal(Sym(symbols[k],Blue,18),Txt(names[k],14.5,White,true)),Gap(Txt(string.Join(", ",InstallGuide.Group(k).Take(3).Select(x=>x.Name))+"…",12.5,Soft),5),Gap(Txt(snap.apps==null?"Lendo…":left==0?"Nada a adicionar":"Adicionar "+left,12.5,left==0?Soft:"89BEFF",true),8));
   var b=Enable(Btn(words,()=>{if(runningSetup||snap.apps==null)return;int before=chosen.Count;chosen.UnionWith(InstallGuide.Pick(k,snap.apps));draft=null;setupTip=names[k]+": "+(chosen.Count-before)+" na seleção. Confira antes de instalar.";Go(page);},Card,12),!runningSetup&&snap.apps!=null&&left>0);b.HorizontalContentAlignment=HorizontalAlignment.Left;b.VerticalContentAlignment=VerticalAlignment.Top;b.Padding=M(16,14,14,14);tiles.Add(b);
  }
  if(narrow){Add(Columns(tiles[0],tiles[1]),12);Add(Columns(tiles[2],tiles[3]),12);}else Add(Columns(tiles.ToArray()),12);
 }
 int appPage;
 void Installed(){
  Say(removeNote);FrameworkElement box;Action show=null;Find("Buscar programa",appQuery,t=>{appQuery=t;appPage=0;show();},out box);Add(Row(box,Gap(Pill("history","Atualizar",Reload),0,0,0,10)),removeNote==""?0:12);
  var holder=new StackPanel();Add(holder,6);var all=snap.apps??new string[0];const int per=20;
  var mapped=Setup.All.Where(x=>x.Wing).Select(x=>new{item=x,hits=all.Where(t=>x.Match(new[]{t})!=null).Take(2).ToArray()}).Where(z=>z.hits.Length==1).ToList();
  show=()=>{
   holder.Children.Clear();var hits=all.Where(x=>Includes(x,appQuery)).ToArray();int pagesN=Math.Max(1,(hits.Length+per-1)/per);appPage=Math.Min(appPage,pagesN-1);
   var turn=Horizontal(Enable(Light("Anterior",()=>{appPage--;show();}),appPage>0),Num((appPage+1)+" de "+pagesN,12.5,Soft),Enable(Light("Próxima",()=>{appPage++;show();}),appPage<pagesN-1));
   holder.Children.Add(Row(Cap(snap.apps==null?"Lendo os programas…":hits.Length+" programas"),pagesN>1?(UIElement)turn:new Border{Height=34}));var card=new StackPanel();
   foreach(var name in hits.Skip(appPage*per).Take(per)){
    string item=name,version="";snap.versions?.TryGetValue(item,out version);var hit=mapped.FirstOrDefault(z=>z.hits[0]==item)?.item;bool can=hit!=null&&hit.Key!="Microsoft.DesktopAppInstaller";if(card.Children.Count>0)card.Children.Add(Separator());
    card.Children.Add(new Border{Child=Row(Stack(Txt(item,14.5,White,true),Gap(Cap(string.IsNullOrEmpty(version)?"Versão não informada":"Versão "+version),2)),can?Enable(Light("Desinstalar",()=>RemoveApp(item,hit)),!doing):Light("Abrir no Windows",()=>OpenSettings("ms-settings:appsfeatures"))),Padding=M(16,9,10,9)});
   }
   if(hits.Length>0)holder.Children.Add(Box(card,Card,0,12));
  };show();
 }

 // ---------- rede: manutenção ----------
 void NetTools(){
  Add(H("Consertar a conexão"),22);
  Add(ItemRow("Limpar cache DNS","Resolve sites que mudaram de endereço.",Pill("history","Limpar",()=>NetRun(0)),"network"),9);
  Add(ItemRow("Renovar endereço IP","Pede um novo endereço ao roteador. A internet cai por alguns segundos.",Pill("history","Renovar",()=>NetRun(1)),"network"),8);
  Add(ItemRow("Redefinir TCP/IP e Winsock","Último recurso para internet com defeito. Apaga IP fixo e exige reinício.",Pill("wrench","Redefinir",()=>NetRun(2)),"wrench"),8);
  Add(ItemRow("Adaptadores de rede","Painel clássico do Windows.",Light("Abrir",()=>OpenLocal("control.exe","ncpa.cpl")),"settings"),8);
 }

 // ---------- reparo ----------
 void Repairs(){
  Say(opsNote);Add(H("Consertar o Windows"),opsNote==""?0:16);string drive=Path.GetPathRoot(Environment.SystemDirectory).Substring(0,2);
  void Fix(string title,string note,string scan,string fix){var a=new StackPanel{Orientation=Orientation.Horizontal};if(scan!=null)a.Children.Add(Gap(Enable(Light("Só verificar",()=>Console24(title,scan)),!doing),0,6));a.Children.Add(Enable(Pill("wrench","Reparar",()=>Console24(title,fix)),!doing));Add(ItemRow(title,note,a,"wrench"),8);}
  Fix("1. Imagem do Windows","Baixa da Microsoft as peças danificadas. Comece por aqui.","Dism /Online /Cleanup-Image /ScanHealth","Dism /Online /Cleanup-Image /RestoreHealth");
  Fix("2. Arquivos do Windows","Troca arquivos protegidos danificados usando a imagem acima.","sfc /verifyonly","sfc /scannow");
  Fix("3. Disco do sistema","Procura erros em "+drive+" com o Windows aberto.",null,"chkdsk "+drive+" /scan");
  Fix("Atualizações antigas","Libera espaço de atualizações já substituídas.",null,"Dism /Online /Cleanup-Image /StartComponentCleanup");
  RepairTools();
 }
 TextBlock stressLive;
 void StressPanel(){
  if(stress!=null){var s=stressLive=Txt(stressNote,15,White,true);Add(Box(Row(s,Pill("x","Parar agora",()=>stress?.Cancel(),true)),"10233A",18,12),12);return;}
  var left=Stack(Horizontal(Sym("zap",Amber,18),H("Teste de esforço")),Gap(Txt("Usa todos os núcleos para revelar travamentos e aquecimento. Acompanhe a temperatura acima e pare se passar de 90 °C. Salve seu trabalho antes.",13,Soft),4));if(stressNote!="")left.Children.Add(Gap(Txt(stressNote,13.5,White,true),8));
  Add(Box(Stack(left,Gap(new WrapPanel{Children={Gap(Switches(new[]{"5 min","15 min","30 min"},stressMinutes==5?0:stressMinutes==15?1:2,k=>{stressMinutes=new[]{5,15,30}[k];Again();}),0,10,4),Gap(Pill("cpu","Processador",()=>StressRun(false)),0,8,4),Gap(Pill("memory-stick","Processador e memória",()=>StressRun(true)),0,0,4)}},14)),Card,18,12),12);
 }

 // ---------- backup ----------
 void BackupCenter(){
  Add(Switches(new[]{"Perfil do PC","Brave","Saves de jogos"},backupTab,k=>{backupTab=k;Go("Backup");}),0);if(backupTab==0)TransferPanel();else if(backupTab==1)BravePanel();else GamesPanel();
 }
 void TransferPanel(){
  Say(transferTip);var kit=new Transfer();kit.Apps.UnionWith(chosen);if(kit.Apps.Count==0&&snap.apps!=null)kit.Apps.UnionWith(Setup.All.Where(p=>p.Wing&&p.Match(snap.apps)!=null));
  kit.Options.UnionWith(Enumerable.Range(0,Engine.Items.Length).Where(i=>Engine.Read(i)==Engine.Items[i].Goal));int count=kit.Apps.Count+kit.Options.Count;
  BackupCard("layers","Guardar antes de formatar",kit.Apps.Count+" programas e "+kit.Options.Count+" ajustes da sua conta, do jeito que estão agora. O arquivo leva só a lista, não os programas.",Enable(Pill("package","Salvar perfil",()=>SaveKit(kit),true),count>0));
  BackupCard("history","Usar depois de formatar","Abra o arquivo .vtxpc. Você revisa tudo antes de qualquer mudança.",Pill("package-open","Abrir perfil",LoadKit));
  if(imported!=null){
   var acts=new List<Button>();if(imported.Apps.Count>0)acts.Add(Enable(Pill("package","Levar "+imported.Apps.Count+" programas para a fila",()=>{if(runningSetup)return;chosen.UnionWith(imported.Apps);draft=null;transferTip="";setupTip="Programas do perfil selecionados. Revise a fila.";OpenTab(0);},true),!runningSetup));
   foreach(string section in new[]{"Otimizar","Privacidade"}){var ids=imported.Options.Where(i=>Engine.Items[i].Section==section&&Engine.Read(i)!=Engine.Items[i].Goal).ToArray();string where=section;if(ids.Length>0)acts.Add(Pill("sliders-horizontal","Marcar "+ids.Length+" em "+where,()=>{Go(where);foreach(int i in ids)flips["m"+i]=true;Again();}));}
   acts.Add(Pill("x","Fechar",()=>{imported=null;transferTip="";Go(page);}));BackupCard("list-checks","Perfil aberto",ProfileList(imported),acts.ToArray());
  }
  Info("Leve também, em cópias separadas, os saves dos jogos, as senhas do navegador e seus arquivos.");
 }
 void Licenses(){
  Add(Pill("clipboard","Licença AGPL do Vértice e créditos",()=>Go("Licença AGPL")),0);
  Add(Box(Txt("Método do teste de velocidade: @cloudflare/speedtest, MIT License, Copyright (c) 2023 Cloudflare, Inc.\nLeitura do processador: módulos PawnIO 0.2.11 de namazso, LGPL-2.1, sem modificação. Código-fonte em github.com/namazso/PawnIO.Modules.\nFórmulas de temperatura conferidas com LibreHardwareMonitor, MPL-2.0.",13,Soft)));
  Add(Box(Txt(@"
ISC License

Copyright (c) 2026 Lucide Icons and Contributors

Permission to use, copy, modify, and/or distribute this software for any
purpose with or without fee is hereby granted, provided that the above
copyright notice and this permission notice appear in all copies.

THE SOFTWARE IS PROVIDED ""AS IS"" AND THE AUTHOR DISCLAIMS ALL WARRANTIES
WITH REGARD TO THIS SOFTWARE INCLUDING ALL IMPLIED WARRANTIES OF
MERCHANTABILITY AND FITNESS. IN NO EVENT SHALL THE AUTHOR BE LIABLE FOR
ANY SPECIAL, DIRECT, INDIRECT, OR CONSEQUENTIAL DAMAGES OR ANY DAMAGES
WHATSOEVER RESULTING FROM LOSS OF USE, DATA OR PROFITS, WHETHER IN AN
ACTION OF CONTRACT, NEGLIGENCE OR OTHER TORTIOUS ACTION, ARISING OUT OF
OR IN CONNECTION WITH THE USE OR PERFORMANCE OF THIS SOFTWARE.

---

The following Lucide icons are derived from the Feather project:

airplay, alert-circle, alert-octagon, alert-triangle, aperture, arrow-down-circle, arrow-down-left, arrow-down-right, arrow-down, arrow-left-circle, arrow-left, arrow-right-circle, arrow-right, arrow-up-circle, arrow-up-left, arrow-up-right, arrow-up, at-sign, calendar, cast, check, chevron-down, chevron-left, chevron-right, chevron-up, chevrons-down, chevrons-left, chevrons-right, chevrons-up, circle, clipboard, clock, code, columns, command, compass, corner-down-left, corner-down-right, corner-left-down, corner-left-up, corner-right-down, corner-right-up, corner-up-left, corner-up-right, crosshair, database, divide-circle, divide-square, dollar-sign, download, external-link, feather, frown, hash, headphones, help-circle, info, italic, key, layout, life-buoy, link-2, link, loader, lock, log-in, log-out, maximize, meh, minimize, minimize-2, minus-circle, minus-square, minus, monitor, moon, more-horizontal, more-vertical, move, music, navigation-2, navigation, octagon, pause-circle, percent, plus-circle, plus-square, plus, power, radio, rss, search, server, share, shopping-bag, sidebar, smartphone, smile, square, table-2, tablet, target, terminal, trash-2, trash, triangle, tv, type, upload, x-circle, x-octagon, x-square, x, zoom-in, zoom-out

The MIT License (MIT) (for the icons listed above)

Copyright (c) 2013-present Cole Bemis

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the ""Software""), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED ""AS IS"", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.


",13)));
 }

 // ---------- verificações internas ----------
 public string TestIsolated(){
  if(!testing)throw new InvalidOperationException();string area="início";int passed=0;
  try{
   snap=Snapshot.Get();foreach(var name in pages.Concat(new[]{"Busca","Licenças"})){area=name;Go(name);var grid=(Grid)Content;var size=new Size(1100,720);grid.Measure(size);grid.Arrange(new Rect(size));grid.UpdateLayout();if(body.Children.Count<2)throw new InvalidDataException();passed++;}
   area="fila";var q=Plan.Create(Setup.All.Where(x=>x.Wing).Take(3));int i=0;q.Run(j=>++i==1?0:3010,()=>false,()=>{});var copy=Plan.Decode(q.Encode());if(!Resume23.Can(copy)||copy.Done!=1||copy.Complete)throw new InvalidDataException();
   Go("Início");return "Telas abertas: "+passed+"\nFila simulada: OK\n\nEste teste não instala nem altera nada.";
  }catch(Exception e){Environment.ExitCode=2;return "Falha em "+area+" depois de "+passed+" telas. Código "+e.HResult.ToString("X8");}finally{meter.Dispose();}
 }
#if PREVIEW
 public void TestLayout(){
  if(!testing)return;
  snap=Snapshot.Get();Console.WriteLine("inventario "+Count(snap.apps)+" apps / "+Count(snap.processes)+" processos / "+Count(snap.running)+" servicos");
  Console.WriteLine("placas conectadas: "+string.Join(" | ",SystemData.Gpus())+"   processador: "+(snap.subtitle??""));
  using(var g=new GpuSense()){var c=g.Read();Console.WriteLine("placa de video: "+(c.Length==0?"sem leitura. "+g.Why:string.Join(" | ",c.Select(x=>x.Name+" "+Deg(x.Temp)+" uso "+x.Load+"% fan "+x.Fan+"% "+x.Rpm+" rpm "+x.Clock+" MHz "+x.Power+" W "+x.Used+" GB"))));gpuNow=c;}
  disks=DiskSense.Read();Console.WriteLine("discos: "+string.Join(" | ",disks.Select(d=>d.Name+" "+d.Kind+" "+Health.Level(d.Health)+" "+(d.Temp<0?"sem sensor":d.Temp+" C"))));
  for(int i=0;i<6;i++){Push(meter.Read());System.Threading.Thread.Sleep(200);}Console.WriteLine("medidor "+string.Join(" ",history.Last().Select(x=>x.ToString("0.0",CultureInfo.InvariantCulture)))+"   clock "+meter.Clock);
  Console.WriteLine("PawnIO instalado: "+CpuSense.Installed);
  // Medição curta pela internet deste PC. Registra o resultado, mas não impede a compilação se estiver sem rede.
  using(var net=new SpeedRun(null,new[]{new SpeedRun.Step('L',0,5),new SpeedRun.Step('D',1000000,3),new SpeedRun.Step('D',10000000,2),new SpeedRun.Step('U',1000000,3)})){if(!Task.Run(()=>net.Run()).Wait(90000)){net.Cancel();Console.WriteLine("internet ao vivo: passou de 90 segundos em "+net.Phase);}else Console.WriteLine("internet ao vivo: "+(net.Problem!=""?net.Problem:"down "+Mb(net.Down)+" up "+Mb(net.Up)+" Mbps, latencia "+MsT(net.Latency)+", variacao "+MsT(net.Jitter)+", perda "+(net.Loss<0?"sem resposta":net.Loss+"%")+", servidor "+net.City+" "+net.Colo+", "+net.Network+", "+net.Family)+(net.Note==""?"":" ("+net.Note+")"));Console.WriteLine("resposta da Cloudflare: "+net.Raw);}
  Console.WriteLine("sem efeito neste PC: "+string.Join(", ",NoEffect.Select(x=>x.Key+" ("+x.Value+")")));
  foreach(var t in new[]{"TelemetryServices","NvidiaTelemetry"}){var z=Ry.Read(Ry.Find(t),Ry.Sid);Console.WriteLine("leitura de "+t+": "+z.Text+", protegidos "+z.Locked+(z.Missing==null?"":", diferentes: "+z.Missing)+(Ry.IsAdmin?" (como administrador)":""));}
  Console.WriteLine("DNS ao vivo: "+string.Join(", ",new[]{1,2,3,4}.Select(i=>NetChange.Names[i]+" "+MsT(DnsRace.Score(NetChange.Servers[i].Split(',')[0])))));
  processes=Proc.Read();svcList=new[]{new Svc{Id="Spooler",Name="Impressão",On=true,Mode=2},new Svc{Id="WinDefend",Name="Antivírus",On=true,Mode=2}};
  Pc.Load();Console.WriteLine("hardware: notebook "+Pc.Now.Laptop+", HD "+Pc.Now.HardDisk+", sem ajuste indicado: "+string.Join(" ",Ry.All.Where(x=>x.Picked&&!x.Rec).Select(x=>x.Tag)));
  foreach(string k in pages.Concat(new[]{"Busca","Licenças","Licença AGPL"})){Go(k);if(body.Children.Count<2)throw new Exception(k);}Console.WriteLine((pages.Length+3)+" pages OK");
  foreach(string k in new[]{"Otimizar","Privacidade","Recursos"}){Go(k);var all=OptionsOf(k).ToArray();Console.WriteLine(k+": "+all.Count(x=>x.State==1)+" ligados, "+all.Count(x=>x.State==2)+" em parte, "+all.Count(x=>x.State==0)+" desligados, "+all.Count(x=>x.State<0)+" nao existem");foreach(var o in all.Where(x=>x.State==0).Take(3))flips[o.Key]=true;Again();if(all.Any(x=>x.State==0)&&fixedActions.Children.Count==0)throw new Exception("barra de aplicar");flips.Clear();}
  scene.Economy(true);Go("Início");if(scene.Available)throw new Exception("modo leve");scene.Economy(false);if(!scene.Light&&!scene.Available)throw new Exception("modo 3D");Console.WriteLine("modo leve OK");
  var grid=(Grid)Content;int shots=0;
  foreach(var size in new[]{new Size(1360,840),new Size(1100,720),new Size(780,560)}){
   Resize(grid,size.Width,size.Height);
   foreach(var name in pages)for(int t=0;t<(name=="Rede"?4:name=="Backup"?3:name=="Debloat"?2:1);t++){
    dnsTab=backupTab=cleanTab=t;Go(name);grid.Measure(size);grid.Arrange(new Rect(size));grid.UpdateLayout();
    if(name=="Otimizar"){if(scroll.ScrollableHeight<=0)throw new Exception("rolagem");scroll.ScrollToBottom();grid.UpdateLayout();if(scroll.VerticalOffset<=0)throw new Exception("fim da rolagem");}
    if(body.Children.OfType<FrameworkElement>().Any(e=>e.ActualWidth>scroll.ViewportWidth+1))throw new Exception("largura "+name);shots++;
   }
  }
  Console.WriteLine(shots+" telas medidas em 3 tamanhos");dnsTab=0;meter.Dispose();
 }
 public void Walk(){
  int i=-12;var t=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(400)};
  t.Tick+=(s,e)=>{i++;if(i<0)return;if(i<pages.Length+5){if(i<pages.Length)Go(pages[i]);else{dnsTab=(i-pages.Length)%4;Go("Rede");if(dnsTab==1&&watch25==null)StartWatch25();}return;}
   if(ryState==null||snap.apps==null||history.Count==0){if(i<90)return;t.Stop();throw new Exception("leituras não terminaram");}t.Stop();StopWatch25();Close();};t.Start();
 }
 // Dados de exemplo só para conferir o desenho.
 public void Demo(){
  snap=new Snapshot{subtitle="Core i5-13400F   ·   Radeon RX 7600   ·   16 GB",apps=Enumerable.Range(1,86).Select(i=>new[]{"Brave","Discord","Steam","Spotify","7-Zip","VLC media player","OBS Studio"}[i%7]+(i>7?" "+i:"")).ToArray(),processes=new string[148],running=new string[92],stopped=new string[120],startup=new string[9],versions=new Dictionary<string,string>(),inventory="Processador\nIntel Core i5-13400F\n\nPlaca de vídeo\nAMD Radeon RX 7600\n\nRAM utilizável pelo Windows\n31,9 GB",used=63,space="145 GB livres"};
  var r=new Random(4);double c=22,g=40;for(int i=0;i<60;i++){c=Math.Max(4,Math.Min(96,c+r.Next(-9,10)));g=Math.Max(4,Math.Min(99,g+r.Next(-12,13)));history.Add(new[]{c,43+i*.05,12,i>30&&i<44?60+r.Next(40):r.Next(6),13.7,31.9,r.Next(4),g});gpuPast.Add(g);}
  gpuNow=new[]{new GpuSense.Card{Name="AMD Radeon RX 7600",Temp=61,Load=g,Fan=46,Clock=1830,Power=92,Used=3.4,Total=6}};cpuRead=54;cpuToken="demo";Pc.Now=new Pc{CpuMaker="GenuineIntel",Ram=15.8,Sticks=2,RamNow=2133,RamRated=3200,Riot=true,Tpm2=true,SecureBoot=true,Vbs=true,Hvci=false,Iommu=true,Panels=new[]{new Pc.Panel{Name="Monitor",Width=1920,Height=1080,Now=60,Best=165}}};senseStarting=true;ryState=Ry.All.Select((x,i)=>new{x,i}).ToDictionary(z=>z.x.Tag,z=>new Ry.State{Total=1,Good=z.i%3==0?1:0,Saved=z.i%6==0});
  disks=new[]{new DiskSense.Disk{Id="0",Name="Kingston NV2 400GB",Kind="SSD NVMe",Size=400,Health=0,Temp=46},new DiskSense.Disk{Id="1",Name="Seagate Barracuda ST2000",Kind="HD",Size=2000,Health=0,Temp=34}};
  processes=new[]{"brave","discord","steam","explorer","dwm","svchost","RiotClientServices","Spotify"}.SelectMany((n,i)=>Enumerable.Range(0,1+i%4).Select(k=>new Proc{Id=1000+i*10+k,Name=n,Mem=(long)(1200-i*130+k*40)*1048576,Cpu=Math.Max(.1,26-i*6)/(k+1)})).ToList();sampled="14:32:10";
  svcList=new[]{new Svc{Id="Spooler",Name="Spooler de Impressão",On=true,Mode=2},new Svc{Id="WSearch",Name="Windows Search",On=true,Mode=12},new Svc{Id="MapsBroker",Name="Gerenciador de Mapas Baixados",Mode=3},new Svc{Id="Fax",Name="Fax",Mode=4},new Svc{Id="WinDefend",Name="Serviço do Microsoft Defender Antivírus",On=true,Mode=2}};
  storeApps=new[]{"Microsoft.BingNews","Microsoft.BingWeather","Clipchamp.Clipchamp","Microsoft.MicrosoftSolitaireCollection","Microsoft.Todos"}.Select(x=>new StoreApp{Name=x,Full=x+"_1"}).ToArray();storePick.Add("Microsoft.BingNews_1");junkSize=UserJunk().Concat(Ry.Junk).Select((x,i)=>new{k=x[0],v=(long)(i*317+40)*1048576}).ToDictionary(x=>x.k,x=>x.v);junkPick.Add("temp");
  dnsMs=new double[]{-1,8.2,14.1,22.5,35.2,41.8,120.4,118.9,121.3,8.9,9.4};wingVersion="v1.12.350";
  demoPast=new[]{new SpeedRun.Past{When=DateTime.Now.AddDays(-1),Down=487.3,Up=251.2,Latency=9.4,Jitter=1.2,Loss=0,City="Porto Alegre"},new SpeedRun.Past{When=DateTime.Now.AddDays(-4),Down=472.8,Up=248.9,Latency=10.1,Jitter=2.4,Loss=0,City="Porto Alegre"}};
  watch25=new PingWatch{On=true};foreach(var n in new[]{new{a="Até o roteador",b="192.168.0.1",m=1},new{a="Até a internet",b="Cloudflare, 1.1.1.1",m=12},new{a="Segunda referência",b="Google, 8.8.8.8",m=21}}){var l=new PingWatch.Lane{Name=n.a,Note=n.b};for(int i=0;i<118;i++)l.Data.Add(n.m>1&&(i==60||i==61||i==84)?-1:n.m+r.Next(n.m>1?6:2)+(n.m>1&&i>55&&i<66?30:0));watch25.Lanes.Add(l);}
 }
 public void DemoFlip(){Go("Otimizar");foreach(var o in OptionsOf("Otimizar").Where(x=>x.State==0).Take(2))flips[o.Key]=true;flips[OptionsOf("Otimizar").First(x=>x.State==1).Key]=false;Again();}
 public void DemoFind(string q){finder.Text=q;}
 public void DemoSpeed(string url){speed=new SpeedRun(new Uri(url));var t=Task.Run(()=>speed.Run());long d=0,u=0;var w=Stopwatch.StartNew();double last=0;while(!t.Wait(150)){double now=w.Elapsed.TotalSeconds,dt=now-last;last=now;long nd=speed.MovedDown,nu=speed.MovedUp;if(nd>d)Flow25(flowDown,(nd-d)*8/1e6/dt);if(nu>u)Flow25(flowUp,(nu-u)*8/1e6/dt);d=nd;u=nu;}Console.WriteLine(speed.Problem+speed.Note);}
#endif
}

// ---------- 2.7 • o PC de quem está usando ----------
// Tudo que depende de hardware passa por aqui. Nenhuma regra conhece um modelo específico: só tipo, fabricante e capacidade.
sealed class Pc{
 public enum Mark{Ok,Look,Unknown}
 public sealed class Tip{public Mark Mark;public string Title="",Text="",Icon="info";public Action<Shell> Fix;public string FixName="";}
 public sealed class Panel{public string Device="",Name="";public int Width,Height,Now,Best;}
 public string CpuMaker="";public bool Laptop,HardDisk,Touch,Riot,Faceit,Soldered;public double Ram=-1;public int Sticks,RamNow,RamRated,Build;
 public string[] Gpus=new string[0];public Panel[] Panels=new Panel[0];
 // nulo = o Windows não respondeu
 public bool? Tpm2,SecureBoot,Vbs,Hvci,Iommu;
 public static Pc Now;
 public static Pc Load(){return Now=Read();}
 static int Int(object o){int v;return int.TryParse(Convert.ToString(o),out v)?v:0;}
 static void Try(Action a){try{a();}catch{}}
 static object Reg(string path,string name){try{return Registry.GetValue(@"HKEY_LOCAL_MACHINE\"+path,name,null);}catch{return null;}}
 static bool Service(string id){try{using(var k=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\"+id))return k!=null;}catch{return false;}}
 static readonly int[] Portable={8,9,10,11,14,30,31,32};
 public static Pc Read(){
  var p=new Pc{Gpus=SystemData.Gpus(),Ram=SystemData.Ram()[1],Riot=Service("vgc")||Service("vgk"),Faceit=Service("FACEIT")||Service("FACEITService"),Build=Int(Reg(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion","CurrentBuildNumber"))};
  p.CpuMaker=Convert.ToString(Reg(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0","VendorIdentifier"));
  Try(()=>Health.Query(@"root\cimv2","SELECT PCSystemType FROM Win32_ComputerSystem",x=>{if(Int(x["PCSystemType"])==2)p.Laptop=true;}));
  Try(()=>Health.Query(@"root\cimv2","SELECT ChassisTypes FROM Win32_SystemEnclosure",x=>{var t=x["ChassisTypes"] as Array;if(t!=null)foreach(var c in t)if(Portable.Contains(Int(c)))p.Laptop=true;}));
  Try(()=>Health.Query(@"root\cimv2","SELECT Capacity, Speed, ConfiguredClockSpeed, SMBIOSMemoryType FROM Win32_PhysicalMemory",x=>{
   p.Sticks++;int type=Int(x["SMBIOSMemoryType"]),rated=Int(x["Speed"]),now=Int(x["ConfiguredClockSpeed"]);if(type==27||type==28||type==29||type==30||type==35)p.Soldered=true;
   if(rated>0)p.RamRated=p.RamRated==0?rated:Math.Min(p.RamRated,rated);if(now>0)p.RamNow=p.RamNow==0?now:Math.Min(p.RamNow,now);}));
  Try(()=>p.HardDisk=DiskSense.Read().Any(d=>d.Kind=="HD"));
  Try(()=>p.Touch=(GetSystemMetrics(94)&0x80)!=0);
  Try(()=>p.Panels=Screens());
  Try(()=>{var v=Reg(@"SYSTEM\CurrentControlSet\Control\SecureBoot\State","UEFISecureBootEnabled");if(v!=null)p.SecureBoot=Int(v)==1;});
  Try(()=>{var t=new TpmInfo();uint r=Tbsi_GetDeviceInfo((uint)Marshal.SizeOf(typeof(TpmInfo)),out t);if(r==0)p.Tpm2=t.version==2;else if(r==0x8028400F)p.Tpm2=false;});
  Try(()=>Health.Query(@"root\Microsoft\Windows\DeviceGuard","SELECT * FROM Win32_DeviceGuard",x=>{
   p.Vbs=Int(x["VirtualizationBasedSecurityStatus"])==2;p.Hvci=Has(x["SecurityServicesRunning"],2);p.Iommu=Has(x["AvailableSecurityProperties"],3);}));
  return p;
 }
 static bool Has(object list,int value){var a=list as Array;if(a==null)return false;foreach(var x in a)if(Int(x)==value)return true;return false;}
 [StructLayout(LayoutKind.Sequential)]struct TpmInfo{public uint structVersion,version,interfaceType,revision;}
 [DllImport("tbs.dll")]static extern uint Tbsi_GetDeviceInfo(uint size,out TpmInfo info);
 [DllImport("user32.dll")]static extern int GetSystemMetrics(int i);

 // ----- monitores -----
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct Adapter{public int size;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string name;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string text;public int flags;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string id;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string key;}
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct Mode{
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string device;public ushort spec,driver,size,extra;public uint fields;public int x,y;public uint orientation,fixedOutput;public short color,duplex,yres,tt,collate;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string form;public ushort logPixels;public uint bits,width,height,flags,hertz,icm,intent,media,dither,r1,r2,panW,panH;}
 [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="EnumDisplayDevicesW")]static extern bool EnumDisplayDevices(string device,uint i,ref Adapter a,uint flags);
 [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="EnumDisplaySettingsW")]static extern bool EnumDisplaySettings(string device,int i,ref Mode m);
 [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="ChangeDisplaySettingsExW")]static extern int ChangeDisplay(string device,ref Mode m,IntPtr w,uint flags,IntPtr p);
 [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="ChangeDisplaySettingsExW")]static extern int ResetDisplay(string device,IntPtr m,IntPtr w,uint flags,IntPtr p);
 static Mode Blank(){return new Mode{size=(ushort)Marshal.SizeOf(typeof(Mode))};}
 static Panel[] Screens(){
  var list=new List<Panel>();
  for(uint i=0;i<16;i++){
   var a=new Adapter();a.size=Marshal.SizeOf(typeof(Adapter));if(!EnumDisplayDevices(null,i,ref a,0))break;if((a.flags&1)==0)continue;
   var now=Blank();if(!EnumDisplaySettings(a.name,-1,ref now))continue;var s=new Panel{Device=a.name,Width=(int)now.width,Height=(int)now.height,Now=(int)now.hertz,Best=(int)now.hertz};
   var m=new Adapter();m.size=Marshal.SizeOf(typeof(Adapter));if(EnumDisplayDevices(a.name,0,ref m,0))s.Name=m.text;
   for(int k=0;k<5000;k++){var x=Blank();if(!EnumDisplaySettings(a.name,k,ref x))break;if(x.width==now.width&&x.height==now.height&&x.bits==now.bits&&(x.flags&2)==0&&x.hertz>s.Best)s.Best=(int)x.hertz;}
   list.Add(s);
  }
  return list.ToArray();
 }
 // Muda só para esta sessão. Sem confirmação, ResetDisplay volta ao que estava gravado, mesmo se o Vértice fechar.
 public static bool SetHertz(Panel p,int hertz,bool keep){var m=Blank();if(!EnumDisplaySettings(p.Device,-1,ref m))return false;m.hertz=(uint)hertz;m.fields=0x400000|0x80000|0x100000;if(ChangeDisplay(p.Device,ref m,IntPtr.Zero,2,IntPtr.Zero)!=0)return false;return ChangeDisplay(p.Device,ref m,IntPtr.Zero,keep?1u:0u,IntPtr.Zero)==0;}
 public static void UndoHertz(Panel p){ResetDisplay(p.Device,IntPtr.Zero,IntPtr.Zero,0,IntPtr.Zero);}

 // ----- regras -----
 public bool Amd=>CpuMaker=="AuthenticAMD";
 // Por que este ajuste não combina com este PC. Nulo quando combina.
 public string Why(string tag){
  switch(tag){
   case "PowerThrottling":case "UsbPowerSaving":case "GpuDriverTweaks":return Laptop?"Não indicado em notebook: gasta mais bateria e esquenta.":null;
   case "Hibernation":return Laptop?"Não indicado em notebook: a hibernação protege seu trabalho quando a bateria acaba.":null;
   case "SysMain":case "Prefetch":return HardDisk?"Não indicado com HD: os programas podem abrir mais devagar.":null;
   case "WindowsInk":case "SpellingAndTypingFeatures":return Touch?"Não indicado com tela de toque ou caneta.":null;
   case "VBS":return Locked(tag);
  }
  return null;
 }
 public string Locked(string tag)=>tag!="VBS"||!Riot&&!Faceit?null:"Bloqueado: "+(Riot&&Faceit?"os anti-cheats da Riot e da FACEIT estão instalados e podem":Riot?"o anti-cheat da Riot está instalado e pode":"o anti-cheat da FACEIT está instalado e pode")+" exigir essa proteção.";
 static string Gb(double v)=>Math.Round(v)+" GB";
 public Tip[] Tips(){
  var t=new List<Tip>();
  foreach(var s in Panels){
   string name=string.IsNullOrEmpty(s.Name)||s.Name.StartsWith("Generic")||s.Name.Contains("PnP")?"Monitor":s.Name;
   if(s.Now<=1)continue;
   if(s.Best>s.Now+2){var x=s;t.Add(new Tip{Mark=Mark.Look,Icon="panels-top-left",Title=name+" em "+s.Now+" Hz",Text="Ele aceita até "+s.Best+" Hz nesta resolução. A imagem fica mais fluida.",FixName="Usar "+s.Best+" Hz",Fix=w=>w.TryHertz(x)});}
   else t.Add(new Tip{Icon="panels-top-left",Title=name+" em "+s.Now+" Hz",Text="Já está no máximo que o Windows oferece em "+s.Width+" × "+s.Height+"."});
  }
  if(Sticks>0){
   string size=Ram>0?Gb(Math.Ceiling(Ram)):"Memória";bool slow=RamNow>0&&RamRated>RamNow*1.05,one=Sticks==1&&!Soldered;
   if(slow)t.Add(new Tip{Mark=Mark.Look,Icon="memory-stick",Title=size+" a "+RamNow+" MT/s",Text="O módulo informa até "+RamRated+" MT/s. Veja na BIOS se o perfil "+(Amd?"EXPO ou XMP":"XMP")+" está ligado e se o processador aceita. O Vértice não mexe na BIOS."});
   if(one)t.Add(new Tip{Mark=Mark.Look,Icon="memory-stick",Title="Um módulo de memória",Text="Dois módulos iguais costumam dar mais desempenho em jogos, principalmente com vídeo integrado."});
   if(!slow&&!one)t.Add(new Tip{Icon="memory-stick",Title=size+(RamNow>0?" a "+RamNow+" MT/s":""),Text=(Soldered?"Memória soldada na placa.":Sticks+" módulos.")+" Nenhum sinal de configuração errada."});
  }
  if(Ram>0&&Ram<7.5)t.Add(new Tip{Mark=Mark.Look,Icon="memory-stick",Title="Pouca memória",Text="Com "+Gb(Ram)+", jogos e navegador abertos juntos podem travar. Aumentar a memória ajuda mais que qualquer ajuste."});
  return t.ToArray();
 }
 static Tip Gate(string title,bool? on,string yes,string no)=>new Tip{Icon="shield-check",Title=title,Mark=on==null?Mark.Unknown:on.Value?Mark.Ok:Mark.Look,Text=on==null?"O Windows não respondeu. Abra o Vértice como administrador e leia de novo.":on.Value?yes:no};
 public Tip[] Gates()=>new[]{
  Gate("TPM 2.0",Tpm2,"Ativo.","Não encontrado. Na BIOS, procure "+(Amd?"fTPM":CpuMaker=="GenuineIntel"?"Intel PTT":"TPM")+"."),
  Gate("Inicialização segura",SecureBoot,"Ativa.","Desligada na BIOS. Antes de ligar, confirme que o Windows usa UEFI."),
  Gate("IOMMU",Iommu,"Disponível.","Não detectado. Na BIOS, procure "+(Amd?"IOMMU":CpuMaker=="GenuineIntel"?"VT-d":"IOMMU ou VT-d")+"."),
  Gate("Segurança por virtualização (VBS)",Vbs,"Em execução.","Parada."),
  Gate("Integridade da memória (HVCI)",Hvci,"Em execução.","Parada. Fica em Segurança do Windows > Isolamento do núcleo.")};
}
partial class Shell{
 // Troca a taxa do monitor e volta sozinho em 15 segundos se ninguém confirmar.
 internal void TryHertz(Pc.Panel p){
  if(testing||Blocked24())return;if(!Pc.SetHertz(p,p.Best,false)){Notice("Monitor","O Windows recusou "+p.Best+" Hz. Nada mudou.");return;}
  int left=15;var text=Txt("",15,White,true);var w=new Window{Title="Vértice",Width=430,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterScreen,Background=B("0D1626"),Topmost=true,ShowInTaskbar=false,FontFamily=FontFamily};if(IsVisible)w.Owner=this;
  bool keep=false;Action show=()=>text.Text="A imagem está boa em "+p.Best+" Hz?\nVolta sozinho em "+left+" s.";show();
  var clock=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};clock.Tick+=(s,e)=>{if(--left<=0)w.Close();else show();};
  w.Content=new Border{Padding=M(24,22,24,22),Child=Stack(text,Gap(Horizontal(Pill("check","Manter",()=>{keep=true;w.Close();},true),Gap(Pill("x","Voltar",()=>w.Close()),0,0,0,9)),18))};
  clock.Start();try{w.ShowDialog();}finally{clock.Stop();if(!keep||!Pc.SetHertz(p,p.Best,true))Pc.UndoHertz(p);}
  PcReload();
 }
 bool pcBusy;
 async void PcReload(){if(testing||pcBusy)return;pcBusy=true;try{await Task.Run(()=>Pc.Load());}catch{}finally{pcBusy=false;}if(!closed&&page=="Hardware")Again();}
 FrameworkElement TipRow(Pc.Tip t){
  string color=t.Mark==Pc.Mark.Ok?Mint:t.Mark==Pc.Mark.Look?Amber:Soft;var left=new DockPanel();var i=Sym(t.Icon,color,18);i.Margin=M(0,2,12);i.VerticalAlignment=VerticalAlignment.Top;left.Children.Add(i);left.Children.Add(Stack(Txt(t.Title,14.5,White,true),Gap(Txt(t.Text,13,Soft),2)));
  return new Border{Padding=M(16,11,14,11),Child=Row(left,t.Fix!=null?(UIElement)Pill("check",t.FixName,()=>t.Fix(this)):Chip(t.Mark==Pc.Mark.Ok?"Certo":t.Mark==Pc.Mark.Look?"Ver":"Sem leitura",color))};
 }
 void PcPanel(){
  var p=Pc.Now;if(p==null){Add(Box(Txt("Lendo a configuração deste PC…",14,Soft)),12);PcReload();return;}
  void Card(string title,string note,Pc.Tip[] tips,UIElement side){if(tips.Length==0)return;var s=new StackPanel();s.Children.Add(new Border{Padding=M(16,14,14,10),Child=side==null?(UIElement)Stack(H(title),Gap(Cap(note),3)):Row(Stack(H(title),Gap(Cap(note),3)),side)});foreach(var x in tips){s.Children.Add(Separator());s.Children.Add(TipRow(x));}Add(Box(s,Shell.Card,0,12),12);}
  Card("Configuração deste PC","O que costuma render mais que um ajuste do Windows.",p.Tips(),Light("Ler de novo",()=>{Pc.Now=null;Again();}));
  string has=p.Riot&&p.Faceit?"Riot e FACEIT instalados. ":p.Riot?"Anti-cheat da Riot instalado. ":p.Faceit?"FACEIT instalado. ":"";
  Card("Pronto para anti-cheat",has+"O Vanguard sob demanda pede os cinco e o Windows 11 25H2. A FACEIT pede TPM, inicialização segura, IOMMU e VBS, aos poucos.",p.Gates(),null);
 }
}

// ---------- 2.7 • novidades dentro do programa ----------
// O texto vem de NOVIDADES.md, colocado aqui pela compilação. O mesmo arquivo alimenta a página do GitHub.
static class News{
 public sealed class Note{public string Title="",Text="";}
 public sealed class Entry{public Version Number;public List<Note> Notes=new List<Note>();}
 const string SeenName="VersaoVista",Key=@"HKEY_CURRENT_USER\Software\Vertice";
 public static readonly Entry[] All=Parse(NewsText.Value);
 // Lê "## 2.7.0" e as linhas "- **Título.** Texto".
 internal static Entry[] Parse(string text){
  var list=new List<Entry>();
  foreach(var raw in (text??"").Split('\n')){
   var line=raw.Trim();Version v;
   if(line.StartsWith("## ",StringComparison.Ordinal)){if(Version.TryParse(line.Substring(3).Trim(),out v))list.Add(new Entry{Number=v});continue;}
   if(list.Count==0||!line.StartsWith("- ",StringComparison.Ordinal))continue;
   var m=System.Text.RegularExpressions.Regex.Match(line.Substring(2),@"^\*\*(.+?)\*\*(.*)$");string title=m.Success?m.Groups[1].Value.Trim():"",rest=(m.Success?m.Groups[2].Value:line.Substring(2)).Replace("**","").Replace("`","").Trim();
   if(m.Success&&(rest.StartsWith(",")||rest.StartsWith(":"))){title=title.TrimEnd('.',':')+(rest.StartsWith(",")?rest.Split(':')[0]:"");int at=rest.IndexOf(':');rest=at<0?"":rest.Substring(at+1).Trim();}
   if(rest!="")rest=char.ToUpper(rest[0],Logic.Pt)+rest.Substring(1);
   list[list.Count-1].Notes.Add(new Note{Title=title.TrimEnd('.',':'),Text=rest});
  }
  return list.Where(x=>x.Notes.Count>0).OrderByDescending(x=>x.Number).ToArray();
 }
 // A última versão aberta nesta conta. Quem vem da 2.6 ou antes não tem esse registro.
 public static Version Seen{
  get{try{Version v;return Version.TryParse(Registry.GetValue(Key,SeenName,"") as string??"",out v)?v:null;}catch{return null;}}
  set{try{Registry.SetValue(Key,SeenName,value.ToString(3));}catch{}}
 }
 // Mostra só para quem atualizou. Numa instalação nova não há o que comparar.
 internal static bool Due(Version seen,Version now,bool usedBefore)=>seen==null?usedBefore:now>seen;
 public static bool UsedBefore(string self){try{return File.Exists(self+".anterior")||Directory.Exists(Setup.Root)&&Directory.EnumerateFiles(Setup.Root,"ajustes-*.txt").Any()||Registry.CurrentUser.OpenSubKey(@"Software\Vertice")!=null;}catch{return false;}}
}
partial class Shell{
 Version newsFrom;bool newsFresh; // de qual versão a pessoa veio, só logo depois de atualizar
 void CheckNews(){
  var seen=News.Seen;newsFresh=News.Due(seen,Updater.Current,News.UsedBefore(SelfPath));newsFrom=seen;
#if !PREVIEW
  News.Seen=Updater.Current;
#endif
  if(newsFresh&&!ResumeRequested&&News.All.Length>0)Go("Novidades");
 }
 void NewsPage(){
  if(newsFresh){
   var text=Stack(Txt("Vértice atualizado para a versão "+Build.Version,18,White,true),Gap(Txt("Veja o que mudou. Esta página continua disponível no menu.",13.5,Soft),4));
   Add(Box(Row(Horizontal(Gap(Sym("circle-check",Mint,26),0,14),text),Pill("check","Entendi",()=>{newsFresh=false;Go("Início");},true)),"12304A",18,12),0);
  }
  bool first=!newsFresh;
  foreach(var e in News.All){
   bool mine=e.Number==Updater.Current,recent=newsFresh&&(newsFrom==null?mine:e.Number>newsFrom);
   var head=Horizontal(H("Versão "+e.Number));if(recent)head.Children.Add(Gap(Chip("Novo",Mint),0,0,0,10));else if(mine)head.Children.Add(Gap(Chip("A sua versão",Blue),0,0,0,10));
   var s=new StackPanel();s.Children.Add(new Border{Padding=M(18,15,16,12),Child=head});
   foreach(var n in e.Notes){s.Children.Add(Separator());var words=n.Title==""?(FrameworkElement)Txt(n.Text,14,White):n.Text==""?Txt(n.Title,14.5,White,true):Stack(Txt(n.Title,14.5,White,true),Gap(Txt(n.Text,13.5,Soft),3));s.Children.Add(new Border{Padding=M(18,12,18,12),Child=words});}
   Add(Box(s,Card,0,12),first?0:12);first=false;
  }
  Add(ItemRow("Histórico completo","Todas as versões publicadas, no GitHub.",Light("Abrir",()=>OpenOfficial("https://github.com/"+Updater.Repo+"/releases")),"history"),12);
 }
}

// ---------- 2.6 • atualização pelo GitHub ----------
// Só aceita o arquivo da página oficial, de versão mais nova e com o SHA-256 que o GitHub publica. Nada é baixado sem a pessoa pedir.
static class Updater{
 public const string Repo="1Gorder/Vertice",Page="https://github.com/"+Repo+"/releases/latest",AssetName="Vertice.exe";
 const string Feed="https://api.github.com/repos/"+Repo+"/releases/latest",OptionName="ProcurarAtualizacao";
 const long MinSize=500000,MaxSize=80L*1024*1024;
 public sealed class Release{public Version Number;public string Url,Hash;public long Size;}
 public static Version Current=>new Version(Build.Version);
 public static bool Enabled{
  get{try{return !Equals(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Vertice",OptionName,1),0);}catch{return true;}}
  set{try{Registry.SetValue(@"HKEY_CURRENT_USER\Software\Vertice",OptionName,value?1:0);}catch{}}
 }
 // Em JSON, aspas dentro de um texto vêm com barra. Por isso estes campos não podem ser imitados pelo texto das novidades.
 static string Field(string json,string name){var m=System.Text.RegularExpressions.Regex.Match(json,"(?<!\\\\)\""+name+"\"\\s*:\\s*(?:\"([^\"\\\\]*)\"|(\\d+))");return !m.Success?null:m.Groups[1].Success?m.Groups[1].Value:m.Groups[2].Value;}
 internal static Release Parse(string json){
  var tag=System.Text.RegularExpressions.Regex.Match(Field(json,"tag_name")??"",@"^v(\d{1,4}\.\d{1,4}\.\d{1,4})$");
  if(!tag.Success)throw new InvalidDataException("Versão publicada sem número válido.");
  var r=new Release{Number=new Version(tag.Groups[1].Value)};
  int at=System.Text.RegularExpressions.Regex.Match(json,"(?<!\\\\)\"name\"\\s*:\\s*\""+System.Text.RegularExpressions.Regex.Escape(AssetName)+"\"").Index;
  if(at==0)throw new InvalidDataException("A versão publicada não tem o programa.");
  string asset=json.Substring(at);var digest=System.Text.RegularExpressions.Regex.Match(Field(asset,"digest")??"","^sha256:([0-9a-fA-F]{64})$");
  long size;if(!digest.Success||!long.TryParse(Field(asset,"size"),out size)||size<MinSize||size>MaxSize)throw new InvalidDataException("A versão publicada não pôde ser conferida.");
  r.Hash=digest.Groups[1].Value.ToUpperInvariant();r.Size=size;r.Url="https://github.com/"+Repo+"/releases/download/v"+tag.Groups[1].Value+"/"+AssetName;
  if(Field(asset,"browser_download_url")!=r.Url)throw new InvalidDataException("O endereço do arquivo não é o oficial.");
  return r;
 }
 internal static bool Trusted(Uri url)=>url.Scheme=="https"&&url.IsDefaultPort&&url.UserInfo==""&&(url.Host=="github.com"&&url.AbsolutePath.StartsWith("/"+Repo+"/releases/download/",StringComparison.Ordinal)||url.Host.EndsWith(".githubusercontent.com",StringComparison.Ordinal));
 static System.Net.Http.HttpClient Client(){var c=new System.Net.Http.HttpClient(new System.Net.Http.HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=TimeSpan.FromSeconds(20)};c.DefaultRequestHeaders.UserAgent.ParseAdd("Vertice/"+Build.Version);return c;}
 // Devolve a versão nova, ou nulo quando esta já é a mais recente ou ainda não há nada publicado.
 public static async Task<Release> Check(){
  using(var client=Client())using(var answer=await client.GetAsync(Feed).ConfigureAwait(false)){
   if(answer.StatusCode==HttpStatusCode.NotFound)return null;
   if(answer.StatusCode!=HttpStatusCode.OK)throw new IOException("O GitHub respondeu "+(int)answer.StatusCode+".");
   var r=Parse(await answer.Content.ReadAsStringAsync().ConfigureAwait(false));return r.Number>Current?r:null;
  }
 }
 static async Task Download(Release r,string file,Action<int> progress){
  using(var cancel=new System.Threading.CancellationTokenSource(TimeSpan.FromMinutes(5)))using(var client=Client()){
   client.Timeout=TimeSpan.FromMinutes(5);var url=new Uri(r.Url);
   for(int step=0;step<5;step++){
    if(!Trusted(url))throw new InvalidDataException("O download saiu do endereço oficial.");
    using(var answer=await client.GetAsync(url,System.Net.Http.HttpCompletionOption.ResponseHeadersRead,cancel.Token).ConfigureAwait(false)){
     int code=(int)answer.StatusCode;if(code>=300&&code<400&&answer.Headers.Location!=null){url=new Uri(url,answer.Headers.Location);continue;}
     if(code!=200)throw new IOException("O GitHub respondeu "+code+".");
     using(var from=await answer.Content.ReadAsStreamAsync().ConfigureAwait(false))using(var abort=cancel.Token.Register(()=>from.Dispose()))using(var to=new FileStream(file,FileMode.Create,FileAccess.Write,FileShare.None)){
      var buf=new byte[65536];int n,last=-1;
      while((n=await from.ReadAsync(buf,0,buf.Length,cancel.Token).ConfigureAwait(false))>0){if(to.Length+n>r.Size)throw new InvalidDataException("O arquivo veio maior que o esperado.");to.Write(buf,0,n);int now=(int)(to.Length*100/r.Size);if(now!=last)progress(last=now);}
      to.Flush(true);
     }
     return;
    }
   }
   throw new IOException("O GitHub redirecionou vezes demais.");
  }
 }
 internal static void Verify(string file,Release r){
  using(var s=File.OpenRead(file)){
   if(s.Length!=r.Size)throw new InvalidDataException("O download veio incompleto.");
   using(var sha=System.Security.Cryptography.SHA256.Create())if(BitConverter.ToString(sha.ComputeHash(s)).Replace("-","")!=r.Hash)throw new InvalidDataException("O arquivo baixado não confere com o publicado.");
  }
 }
 // Um programa aberto pode ser renomeado, mas não apagado. O antigo fica guardado até o novo abrir.
 internal static void Swap(string fresh,string self){
  string old=self+".anterior";if(File.Exists(old))File.Delete(old);File.Move(self,old);
  try{File.Move(fresh,self);}catch{File.Move(old,self);throw;}
 }
 internal static void Undo(string self){string old=self+".anterior";if(!File.Exists(old))return;if(File.Exists(self))File.Delete(self);File.Move(old,self);}
 public static async Task Install(Release r,string self,Action<int> progress){
  string fresh=self+".novo";
  try{
   await Download(r,fresh,progress).ConfigureAwait(false);Verify(fresh,r);
   var id=AssemblyName.GetAssemblyName(fresh);if(id.Name!="Vertice"||id.Version.ToString(3)!=r.Number.ToString(3))throw new InvalidDataException("O arquivo baixado não é esta versão do Vértice.");
   Swap(fresh,self);
  }finally{try{if(File.Exists(fresh))File.Delete(fresh);}catch{}}
 }
 // Chamado depois que esta versão abriu: a anterior já pode sair.
 public static async Task Clean(string self){for(int i=0;i<10;i++){await Task.Delay(2000).ConfigureAwait(false);try{if(File.Exists(self+".anterior"))File.Delete(self+".anterior");return;}catch{}}}
}
partial class Shell{
 Updater.Release fresh;string upNote="";bool upBusy;TextBlock upLive;
 async void LookForUpdate(bool asked){
  if(testing||upBusy)return;upBusy=true;if(asked){upNote="Procurando…";Again();}
  try{fresh=await Task.Run(()=>Updater.Check());upNote=fresh!=null||!asked?"":"Você já tem a versão mais recente.";}
  catch(Exception e){if(asked)upNote="Não consegui consultar o GitHub. "+(e is InvalidDataException||e is IOException?e.Message:"Confira a internet.");}
  finally{upBusy=false;}
  if(!closed&&(asked&&page=="Configurações"||fresh!=null&&(page=="Início"||page=="Configurações")))Again();
 }
 async void UpdateNow(){
  if(fresh==null||upBusy)return;if(Blocked24()){Notice("Atualização","Aguarde a operação atual terminar.");return;}
  upBusy=true;doing=true;upNote="Baixando a versão "+fresh.Number+"…";Again();bool ready=false;var r=fresh;string self=SelfPath;
  try{await Task.Run(()=>Updater.Install(r,self,p=>Dispatcher.BeginInvoke((Action)(()=>{if(upLive!=null)upLive.Text="Baixando a versão "+r.Number+"   ·   "+p+"%";}))));ready=true;}
  catch(UnauthorizedAccessException){upNote="O Windows não deixa gravar nesta pasta. Mova o Vértice para outra, como Documentos, e tente de novo.";}
  catch(Exception e){upNote="A atualização não foi feita e nada mudou. "+(e is InvalidDataException||e is IOException?e.Message:"Confira a internet.");}
  finally{upBusy=false;doing=false;}
  if(ready){try{Process.Start(new ProcessStartInfo(self){UseShellExecute=true});Close();return;}catch{try{await Task.Run(()=>Updater.Undo(self));}catch{}upNote="A versão nova não abriu. Voltei para a anterior.";}}
  if(!closed)Again();
 }
 void UpdateCard(double top=0){
  if(fresh==null&&upNote=="")return;
  if(fresh==null){Say(upNote,Blue,top);return;}
  upLive=Txt(upNote!=""?upNote:"Você usa a "+Build.Version+". O Vértice baixa, confere e abre de novo mostrando o que mudou.",13,Soft);
  Add(Box(Row(Stack(Txt("Versão "+fresh.Number+" disponível",16,White,true),Gap(upLive,3)),Horizontal(Light("Novidades",()=>OpenOfficial(Updater.Page)),Gap(Enable(Pill("arrow-down","Atualizar",UpdateNow,true),!upBusy),0,0,0,8))),"152B4A",15),top);
 }
}
