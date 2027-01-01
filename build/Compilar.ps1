#Requires -Version 7.4
# Testa e compila o Vértice. Só usa o Windows e o PowerShell 7. Nada é instalado.
#   pwsh build/Compilar.ps1 -Saida <pasta>
[CmdletBinding()]
param([string]$Saida=(Join-Path (Split-Path $PSScriptRoot) 'saida'),[string]$Nome='Vertice.exe')
$ErrorActionPreference='Stop'
$Saida=[IO.Path]::GetFullPath($Saida,(Get-Location).ProviderPath)
$raiz=Split-Path $PSScriptRoot
$fontes=@(Get-ChildItem -LiteralPath (Join-Path $raiz 'src') -Filter *.cs | Sort-Object Name | ForEach-Object FullName)
$testes=Join-Path $raiz 'testes/Testes.cs'
$principal=[IO.File]::ReadAllText((Join-Path $raiz 'src/Vertice.cs'))
if($principal -notmatch 'const string Version="(\d+\.\d+\.\d+)"'){throw 'Versão não encontrada em src/Vertice.cs'}
$versao=$Matches[1]
Write-Output "Vértice $versao"
$novidades=[IO.File]::ReadAllText((Join-Path $raiz 'NOVIDADES.md'))
if($novidades -notmatch "(?m)^## $([regex]::Escape($versao))\s*$"){throw "Falta a seção ## $versao em NOVIDADES.md"}

$temp=Join-Path ([IO.Path]::GetTempPath()) ('Vertice-Build-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path (Join-Path $temp 'work/final'),(Join-Path $temp 'outputs') | Out-Null
$antes=Get-Location
Set-Location -LiteralPath $temp

function Build-Vertice([string]$etapa){
 $fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
 $refs=foreach($n in 'mscorlib','System.Security','System','System.Core','System.Management','System.ServiceProcess','System.Windows.Forms','System.Net.Http','System.IO.Compression','System.Web.Extensions','System.Xaml','System.Drawing','Microsoft.VisualBasic','WPF\WindowsBase','WPF\PresentationCore','WPF\PresentationFramework','WPF\UIAutomationClient','WPF\UIAutomationTypes'){
  [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$fx\$n.dll")
 }
 $defs="#define FINAL`n#define TOOLS`n"
 if($etapa -eq 'check'){$defs="#define CHECK`n"+$defs}elseif($etapa -eq 'preview'){$defs="#define PREVIEW`n"+$defs}
 $lista=$fontes;if($etapa -eq 'check'){$lista+=$testes}
 $trees=foreach($p in $lista){[Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($defs+[IO.File]::ReadAllText($p))}
 $tipo=if($etapa -eq 'app'){'WindowsApplication'}else{'ConsoleApplication'}
 $opts=[Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::$tipo).WithOptimizationLevel('Release').WithPlatform('X64')
 if($etapa -ne 'app'){$opts=$opts.WithMainTypeName($(if($etapa -eq 'check'){'Checks'}else{'Entry'}))}
 # As novidades do programa e as do GitHub saem do mesmo arquivo.
 $trees=@($trees)+[Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText('static class NewsText{public const string Value=@"'+$novidades.Replace('"','""')+'";}')
 $c=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('Vertice',[Microsoft.CodeAnalysis.SyntaxTree[]]$trees,[Microsoft.CodeAnalysis.MetadataReference[]]$refs,$opts)
 $alvo=Join-Path $temp $(if($etapa -eq 'app'){'outputs\Vertice.exe'}else{"work\$etapa.exe"})
 $dest=[IO.File]::Create($alvo);$ico=$null
 # O ícone é desenhado pelo próprio programa na etapa preview.
 if($etapa -eq 'app'){$ico=[IO.File]::OpenRead((Join-Path $temp 'work\v25.ico'))}
 try{
  $win32=$c.CreateDefaultWin32Resources($true,$false,$null,$ico)
  $r=$c.Emit($dest,$null,$null,$win32,[Collections.Generic.List[Microsoft.CodeAnalysis.ResourceDescription]]::new())
 }finally{$dest.Dispose();if($ico){$ico.Dispose()}}
 $r.Diagnostics | Where-Object Severity -ne 'Hidden' | ForEach-Object {$_.ToString()}
 if(!$r.Success){throw "Erro de compilação em $etapa"}
}
try{
 foreach($etapa in 'check','preview','app'){
  Write-Output "--- $etapa"
  Build-Vertice $etapa
  if($etapa -ne 'app'){& ".\work\$etapa.exe";if($LASTEXITCODE -ne 0){throw "Falha na etapa $etapa (código $LASTEXITCODE)"}}
 }
 New-Item -ItemType Directory -Path $Saida -Force | Out-Null
 $final=Join-Path $Saida $Nome
 Copy-Item -LiteralPath '.\outputs\Vertice.exe' -Destination $final -Force
 Write-Output "SHA256 $((Get-FileHash -LiteralPath $final).Hash)"
 Write-Output "PRONTO. Abra $final"
}finally{Set-Location $antes;Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue}
