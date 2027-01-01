// SPDX-License-Identifier: AGPL-3.0-only
// Vértice • catálogo de ajustes. Identificadores e operações adaptados do RyTuneX 1.8.1, de Rayen Ghanmi e colaboradores (AGPL-3.0).
// Textos, grupos, forma de gravar, conferir e desfazer: Vértice.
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

// Dados extraídos do código do RyTuneX 1.8.1. + aplicar, - desfazer sem cópia.
static class RyData {
 public const string Catalog=@"#UsbPowerSaving¦0¦0¦1¦¦USB sempre pronto¦As portas USB não entram em economia de energia. Evita demora de mouse, teclado e controle ao acordar.¦Jogos, mouse e teclado
+P¦Get-CimInstance -Namespace root\wmi -ClassName MSPower_DeviceEnable -ErrorAction SilentlyContinue | Where-Object { $_.InstanceName -match 'USB\\ROOT' -and $_.Enable } | Set-CimInstance -Property @{ Enable = $false }
+C¦powercfg.exe¦/SETACVALUEINDEX SCHEME_CURRENT 2a737441-1930-4402-8d77-b2bebba308a3 48e6b7a6-50f5-4782-a5d4-53bb8f07e226 0¦
+C¦powercfg.exe¦/SETACTIVE SCHEME_CURRENT¦
-P¦Get-CimInstance -Namespace root\wmi -ClassName MSPower_DeviceEnable -ErrorAction SilentlyContinue | Where-Object { $_.InstanceName -match 'USB\\ROOT' -and -not $_.Enable } | Set-CimInstance -Property @{ Enable = $true }
-C¦powercfg.exe¦/SETACVALUEINDEX SCHEME_CURRENT 2a737441-1930-4402-8d77-b2bebba308a3 48e6b7a6-50f5-4782-a5d4-53bb8f07e226 1¦
-C¦powercfg.exe¦/SETACTIVE SCHEME_CURRENT¦
#PowerThrottling¦0¦0¦1¦R¦Programas sem freio de energia¦O Windows deixa de reduzir o processador dos programas para poupar energia. Gasta mais bateria em notebook.¦Jogos, mouse e teclado
+S¦M¦SYSTEM\CurrentControlSet\Control\Power\PowerThrottling¦PowerThrottlingOff¦DWORD¦1
+S¦M¦SYSTEM\CurrentControlSet\Control\USB\AutomaticSurpriseRemoval¦AttemptRecoveryFromUsbPowerDrain¦DWORD¦0
-D¦M¦SYSTEM\CurrentControlSet\Control\Power\PowerThrottling¦PowerThrottlingOff
-D¦M¦SYSTEM\CurrentControlSet\Control\USB\AutomaticSurpriseRemoval¦AttemptRecoveryFromUsbPowerDrain
#MenuShowDelay¦0¦0¦1¦R¦Menus instantâneos¦Tira a pequena espera antes de um menu abrir.¦Explorador e menus
+S¦U¦Control Panel\Desktop¦MenuShowDelay¦SZ¦0
-D¦U¦Control Panel\Desktop¦MenuShowDelay
#MouseHoverTime¦0¦1¦0¦R¦Resposta imediata do ponteiro¦Dicas e miniaturas aparecem sem esperar o ponteiro ficar parado.¦Jogos, mouse e teclado
+S¦U¦Control Panel\Mouse¦MouseHoverTime¦SZ¦0
-D¦U¦Control Panel\Mouse¦MouseHoverTime
#KeyboardLatency¦0¦0¦1¦¦Teclado mais ágil¦Ao segurar uma tecla, a repetição começa antes e corre mais rápido.¦Jogos, mouse e teclado
+S¦U¦Control Panel\Keyboard¦KeyboardDelay¦SZ¦0
+S¦U¦Control Panel\Keyboard¦KeyboardSpeed¦SZ¦31
+S¦A¦.DEFAULT\Control Panel\Keyboard¦KeyboardDelay¦SZ¦0
+S¦A¦.DEFAULT\Control Panel\Keyboard¦KeyboardSpeed¦SZ¦31
-S¦U¦Control Panel\Keyboard¦KeyboardDelay¦SZ¦1
-S¦U¦Control Panel\Keyboard¦KeyboardSpeed¦SZ¦31
-S¦A¦.DEFAULT\Control Panel\Keyboard¦KeyboardDelay¦SZ¦1
-S¦A¦.DEFAULT\Control Panel\Keyboard¦KeyboardSpeed¦SZ¦31
#MouseAcceleration¦0¦0¦1¦¦Mira sem aceleração¦O ponteiro anda sempre a mesma distância para o mesmo movimento da mão. O DPI do mouse não muda.¦Jogos, mouse e teclado
+S¦U¦Control Panel\Mouse¦MouseSpeed¦SZ¦0
+S¦U¦Control Panel\Mouse¦MouseThreshold1¦SZ¦0
+S¦U¦Control Panel\Mouse¦MouseThreshold2¦SZ¦0
-S¦U¦Control Panel\Mouse¦MouseSpeed¦SZ¦1
-S¦U¦Control Panel\Mouse¦MouseThreshold1¦SZ¦6
-S¦U¦Control Panel\Mouse¦MouseThreshold2¦SZ¦10
#AutoComplete¦0¦3¦0¦¦Campos sem sugestões automáticas¦O Explorador e a janela Executar deixam de completar o que você digita.¦Explorador e menus
+D¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer\AutoComplete¦Append Completion
+D¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer\AutoComplete¦AutoSuggest
-S¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer\AutoComplete¦Append Completion¦SZ¦yes
-S¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer\AutoComplete¦AutoSuggest¦SZ¦yes
#WindowShake¦0¦0¦1¦E¦Não minimizar ao sacudir¦Balançar uma janela deixa de esconder as outras.¦Explorador e menus
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced¦DisallowShaking¦DWORD¦1
-D¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced¦DisallowShaking
#GlobalTimerResolution¦0¦0¦1¦R¦Temporizador preciso para todos¦Volta ao comportamento antigo, em que o pedido de precisão de um programa vale para o sistema inteiro. O ganho varia por jogo.¦Jogos, mouse e teclado
+S¦M¦SYSTEM\CurrentControlSet\Control\Session Manager\kernel¦GlobalTimerResolutionRequests¦DWORD¦1
-D¦M¦SYSTEM\CurrentControlSet\Control\Session Manager\kernel¦GlobalTimerResolutionRequests
#HPET¦0¦2¦0¦R¦Trocar a fonte do relógio (HPET)¦Muda como o Windows marca o tempo. Pode melhorar ou piorar conforme a placa-mãe, então compare antes de manter.¦Jogos, mouse e teclado
+C¦bcdedit.exe¦/deletevalue useplatformclock¦t
+C¦bcdedit.exe¦/set useplatformtick yes¦
-C¦bcdedit.exe¦/deletevalue useplatformclock¦t
-C¦bcdedit.exe¦/deletevalue useplatformtick¦t
#DynamicTick¦0¦2¦0¦R¦Relógio em ritmo constante¦O processador deixa de pausar o relógio interno quando está livre (dynamic tick). Gasta mais energia em repouso.¦Jogos, mouse e teclado
+C¦bcdedit.exe¦/set disabledynamictick yes¦
-C¦bcdedit.exe¦/deletevalue disabledynamictick¦t
#SysMain¦0¦1¦0¦¦Parar o pré-carregamento de programas¦Desliga o SysMain, que deixa na memória o que você mais usa. Em HD comum, os programas podem abrir mais devagar.¦Memória e disco
+V¦SysMain¦4
+S¦M¦SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\PrefetchParameters¦EnableSuperfetch¦DWORD¦0
+S¦M¦SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\PrefetchParameters¦SfTracingState¦DWORD¦1
-V¦SysMain¦2
-S¦M¦SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\PrefetchParameters¦EnableSuperfetch¦DWORD¦1
-D¦M¦SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\PrefetchParameters¦SfTracingState
#Prefetch¦0¦2¦0¦R¦Parar o registro de abertura¦Desliga o Prefetch. Raramente ajuda e costuma deixar a abertura dos programas mais lenta.¦Memória e disco
+S¦M¦SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\PrefetchParameters¦EnablePrefetcher¦DWORD¦0
+S¦M¦SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\PrefetchParameters¦EnableSuperfetch¦DWORD¦0
-S¦M¦SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\PrefetchParameters¦EnablePrefetcher¦DWORD¦3
-S¦M¦SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\PrefetchParameters¦EnableSuperfetch¦DWORD¦3
#LargeSystemCache¦0¦2¦0¦R¦Mais memória para arquivos¦Reserva mais RAM para o cache de arquivos. Faz sentido em servidor de arquivos, não em PC de jogos.¦Memória e disco
+S¦M¦SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management¦LargeSystemCache¦DWORD¦1
-S¦M¦SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management¦LargeSystemCache¦DWORD¦0
#NDU¦0¦1¦0¦R¦Parar o contador de dados de rede¦Desliga o NDU, que em alguns PCs consome memória aos poucos. O Windows deixa de mostrar o uso de dados por programa.¦Memória e disco
+V¦Ndu¦4
-V¦Ndu¦2
#PageFileEncryption¦0¦1¦0¦R¦Memória virtual sem criptografia¦É o padrão do Windows. Serve para garantir que continue assim.¦Memória e disco
+S¦M¦SYSTEM\CurrentControlSet\Control\FileSystem¦NtfsEncryptPagingFile¦DWORD¦0
-S¦M¦SYSTEM\CurrentControlSet\Control\FileSystem¦NtfsEncryptPagingFile¦DWORD¦0
#GamingMode¦0¦0¦1¦¦Modo de Jogo do Windows¦Dá preferência ao jogo aberto e liga o agendamento da GPU por hardware.¦Jogos, mouse e teclado
+S¦M¦SYSTEM\CurrentControlSet\Control\GraphicsDrivers¦HwSchMode¦DWORD¦2
+S¦U¦Software\Microsoft\GameBar¦AllowAutoGameMode¦DWORD¦1
+S¦U¦Software\Microsoft\GameBar¦AutoGameModeEnabled¦DWORD¦1
-S¦M¦SYSTEM\CurrentControlSet\Control\GraphicsDrivers¦HwSchMode¦DWORD¦1
-S¦U¦Software\Microsoft\GameBar¦AllowAutoGameMode¦DWORD¦0
-S¦U¦Software\Microsoft\GameBar¦AutoGameModeEnabled¦DWORD¦0
#FullscreenOptimizations¦0¦0¦1¦¦Tela cheia otimizada¦Deixa o Windows cuidar da tela cheia, com troca rápida entre janelas. Alguns jogos antigos preferem o modo exclusivo.¦Jogos, mouse e teclado
+S¦U¦System\GameConfigStore¦GameDVR_DXGIHonorFSEWindowsCompatible¦DWORD¦0
+S¦U¦System\GameConfigStore¦GameDVR_FSEBehavior¦DWORD¦0
+S¦U¦System\GameConfigStore¦GameDVR_FSEBehaviorMode¦DWORD¦0
+S¦U¦System\GameConfigStore¦GameDVR_HonorUserFSEBehaviorMode¦DWORD¦0
-S¦U¦System\GameConfigStore¦GameDVR_DXGIHonorFSEWindowsCompatible¦DWORD¦1
-S¦U¦System\GameConfigStore¦GameDVR_FSEBehavior¦DWORD¦2
-S¦U¦System\GameConfigStore¦GameDVR_FSEBehaviorMode¦DWORD¦2
-S¦U¦System\GameConfigStore¦GameDVR_HonorUserFSEBehaviorMode¦DWORD¦1
#GpuDriverTweaks¦0¦2¦0¦R¦Placa de vídeo sem economia¦Reduz a economia de energia da placa. Ela pode esquentar e gastar mais em repouso. Teste antes de manter.¦Jogos, mouse e teclado
+S¦M¦SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\[AMD]¦EnableULPS¦DWORD¦0
+S¦M¦SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\[AMD]¦DisablePowerGating¦DWORD¦1
+S¦M¦SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\[AMD]¦PP_GPUPowerDownEnabled¦DWORD¦0
+S¦M¦SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\[AMD]¦DisableDynamicPstate¦DWORD¦1
+S¦M¦SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\[AMD]¦DisableVCEPowerGating¦DWORD¦1
+S¦M¦SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\[AMD]¦DisableVceClockGating¦DWORD¦1
+S¦M¦SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\[AMD]¦EnableUvdClockGating¦DWORD¦0
+S¦M¦SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\[AMD]¦EnableVceSwClockGating¦DWORD¦0
+S¦M¦SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\[AMD]¦EnableAspmL0s¦DWORD¦0
+S¦M¦SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\[AMD]¦EnableAspmL1¦DWORD¦0
+S¦M¦SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\[NVIDIA]¦DisableDynamicPstate¦DWORD¦1
+S¦M¦SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\[NVIDIA]¦DisableASyncPstates¦DWORD¦1
+S¦M¦SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\[INTEL]¦Display1_DisableAsyncFlips¦DWORD¦1
+S¦M¦SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\[INTEL]¦AdaptiveVsyncEnable¦DWORD¦0
-D¦M¦SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\[AMD]¦EnableULPS
-D¦M¦SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\[AMD]¦DisablePowerGating
-D¦M¦SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\[AMD]¦PP_GPUPowerDownEnabled
-D¦M¦SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\[AMD]¦DisableDynamicPstate
-D¦M¦SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\[AMD]¦DisableVCEPowerGating
-D¦M¦SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\[AMD]¦DisableVceClockGating
-D¦M¦SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\[AMD]¦EnableUvdClockGating
-D¦M¦SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\[AMD]¦EnableVceSwClockGating
-D¦M¦SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\[AMD]¦EnableAspmL0s
-D¦M¦SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\[AMD]¦EnableAspmL1
-D¦M¦SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\[NVIDIA]¦DisableDynamicPstate
-D¦M¦SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\[NVIDIA]¦DisableASyncPstates
-D¦M¦SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\[INTEL]¦Display1_DisableAsyncFlips
-D¦M¦SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\[INTEL]¦AdaptiveVsyncEnable
#SystemProfile¦0¦0¦1¦R¦Jogo na frente da fila¦Dá ao jogo e ao áudio mais prioridade de processador, vídeo e rede. Exige reinício.¦Jogos, mouse e teclado
+S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile¦SystemResponsiveness¦DWORD¦10
+S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile¦NoLazyMode¦DWORD¦1
+S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile¦AlwaysOn¦DWORD¦1
+S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile¦NetworkThrottlingIndex¦DWORD¦4294967295
+S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games¦GPU Priority¦DWORD¦8
+S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games¦Priority¦DWORD¦8
+S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games¦Scheduling Category¦SZ¦High
+S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games¦SFIO Priority¦SZ¦High
+S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Low Latency¦GPU Priority¦DWORD¦8
+S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Low Latency¦Priority¦DWORD¦8
+S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Low Latency¦Scheduling Category¦SZ¦High
+S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Low Latency¦SFIO Priority¦SZ¦High
+S¦M¦SYSTEM\CurrentControlSet\Control\GraphicsDrivers¦HwSchMode¦DWORD¦2
+S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\SearchIndexer.exe\PerfOptions¦CpuPriorityClass¦DWORD¦5
+S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\ctfmon.exe\PerfOptions¦CpuPriorityClass¦DWORD¦5
+S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\fontdrvhost.exe\PerfOptions¦CpuPriorityClass¦DWORD¦1
+S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\fontdrvhost.exe\PerfOptions¦IoPriority¦DWORD¦0
+S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\sihost.exe\PerfOptions¦CpuPriorityClass¦DWORD¦1
+S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\sihost.exe\PerfOptions¦IoPriority¦DWORD¦0
-S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile¦SystemResponsiveness¦DWORD¦20
-D¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile¦NoLazyMode
-D¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile¦AlwaysOn
-S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile¦NetworkThrottlingIndex¦DWORD¦10
-S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games¦GPU Priority¦DWORD¦2
-S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games¦Priority¦DWORD¦2
-S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games¦Scheduling Category¦SZ¦Medium
-S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games¦SFIO Priority¦SZ¦Normal
-S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Low Latency¦GPU Priority¦DWORD¦2
-S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Low Latency¦Priority¦DWORD¦2
-S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Low Latency¦Scheduling Category¦SZ¦Medium
-S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Low Latency¦SFIO Priority¦SZ¦Normal
-D¦M¦SYSTEM\CurrentControlSet\Control\GraphicsDrivers¦HwSchMode
-X¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\SearchIndexer.exe\PerfOptions
-X¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\ctfmon.exe\PerfOptions
-X¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\fontdrvhost.exe\PerfOptions
-X¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\sihost.exe\PerfOptions
#OptimizeNTFS¦0¦0¦1¦R¦Menos gravações no disco¦O Windows para de anotar cada leitura de arquivo e de criar nomes curtos do tempo do DOS.¦Memória e disco
+S¦M¦SYSTEM\CurrentControlSet\Control\FileSystem¦NtfsDisableLastAccessUpdate¦DWORD¦2147483649
+S¦M¦SYSTEM\CurrentControlSet\Control\FileSystem¦NtfsDisable8dot3NameCreation¦DWORD¦1
+S¦M¦SYSTEM\CurrentControlSet\Control\FileSystem¦NtfsMftZoneReservation¦DWORD¦2
-S¦M¦SYSTEM\CurrentControlSet\Control\FileSystem¦NtfsDisableLastAccessUpdate¦DWORD¦2147483650
-S¦M¦SYSTEM\CurrentControlSet\Control\FileSystem¦NtfsDisable8dot3NameCreation¦DWORD¦2
-S¦M¦SYSTEM\CurrentControlSet\Control\FileSystem¦NtfsMftZoneReservation¦DWORD¦0
#PrioritizeForegroundApplications¦0¦0¦1¦R¦Foco na janela ativa¦O programa que está na sua frente recebe mais tempo de processador.¦Jogos, mouse e teclado
+S¦M¦SYSTEM\CurrentControlSet\Control\PriorityControl¦Win32PrioritySeparation¦DWORD¦42
-S¦M¦SYSTEM\CurrentControlSet\Control\PriorityControl¦Win32PrioritySeparation¦DWORD¦2
#LowDiskSpaceChecks¦0¦1¦0¦¦Silenciar o aviso de disco cheio¦O alerta de pouco espaço deixa de aparecer. Acompanhe o espaço por conta própria.¦Memória e disco
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Policies\Explorer¦NoLowDiskSpaceChecks¦DWORD¦1
-S¦U¦Software\Microsoft\Windows\CurrentVersion\Policies\Explorer¦NoLowDiskSpaceChecks¦DWORD¦0
#FileExtensionsAndHiddenFiles¦0¦3¦0¦E¦Ver extensões e itens ocultos¦Mostra o final do nome dos arquivos, como .exe, e as pastas escondidas.¦Explorador e menus
+S¦U¦SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Advanced¦HideFileExt¦DWORD¦0
+S¦U¦SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Advanced¦Hidden¦DWORD¦1
-S¦U¦SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Advanced¦HideFileExt¦DWORD¦1
-S¦U¦SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Advanced¦Hidden¦DWORD¦2
#LinkResolve¦0¦1¦0¦¦Não procurar atalhos quebrados¦Quando o destino de um atalho some, o Windows avisa logo em vez de procurar pelo disco.¦Explorador e menus
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Policies\Explorer¦LinkResolveIgnoreLinkInfo¦DWORD¦1
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Policies\Explorer¦NoResolveSearch¦DWORD¦1
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Policies\Explorer¦NoResolveTrack¦DWORD¦1
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Policies\Explorer¦NoInternetOpenWith¦DWORD¦1
-D¦U¦Software\Microsoft\Windows\CurrentVersion\Policies\Explorer¦LinkResolveIgnoreLinkInfo
-D¦U¦Software\Microsoft\Windows\CurrentVersion\Policies\Explorer¦NoResolveSearch
-D¦U¦Software\Microsoft\Windows\CurrentVersion\Policies\Explorer¦NoResolveTrack
-D¦U¦Software\Microsoft\Windows\CurrentVersion\Policies\Explorer¦NoInternetOpenWith
#BackgroundApps¦0¦0¦1¦¦Conter aplicativos em segundo plano¦Os aplicativos da Store param de trabalhar quando estão fechados. Alguns podem atrasar avisos.¦Desempenho do sistema
+S¦U¦Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications¦GlobalUserDisabled¦DWORD¦1
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Search¦BackgroundAppGlobalToggle¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\AppPrivacy¦LetAppsRunInBackground¦DWORD¦0
+S¦M¦SOFTWARE\Microsoft\ClickToRun\OverRide¦DisableLogManagement¦DWORD¦1
+S¦M¦SOFTWARE\Microsoft\Office\ClickToRun\Configuration¦TimerInterval¦SZ¦900000
+S¦M¦Software\Microsoft\Windows\CurrentVersion\Policies\System¦MSAOptional¦DWORD¦1
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Policies\Explorer¦NoPublishingWizard¦DWORD¦1
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Policies\Explorer¦NoWebServices¦DWORD¦1
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Policies\Explorer¦NoOnlinePrintsWizard¦DWORD¦1
-S¦U¦Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications¦GlobalUserDisabled¦DWORD¦0
-D¦U¦Software\Microsoft\Windows\CurrentVersion\Search¦BackgroundAppGlobalToggle
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\AppPrivacy¦LetAppsRunInBackground
-D¦M¦SOFTWARE\Microsoft\ClickToRun\OverRide¦DisableLogManagement
-D¦M¦SOFTWARE\Microsoft\Office\ClickToRun\Configuration¦TimerInterval
-D¦M¦Software\Microsoft\Windows\CurrentVersion\Policies\System¦MSAOptional
-D¦U¦Software\Microsoft\Windows\CurrentVersion\Policies\Explorer¦NoPublishingWizard
-D¦U¦Software\Microsoft\Windows\CurrentVersion\Policies\Explorer¦NoWebServices
-D¦U¦Software\Microsoft\Windows\CurrentVersion\Policies\Explorer¦NoOnlinePrintsWizard
#CrashDump¦0¦1¦0¦¦Relatório pequeno de tela azul¦Uma falha grava poucos KB, em vez de copiar boa parte da memória para o disco.¦Memória e disco
+S¦M¦SYSTEM\CurrentControlSet\Control\CrashControl¦CrashDumpEnabled¦DWORD¦3
-D¦M¦SYSTEM\CurrentControlSet\Control\CrashControl¦CrashDumpEnabled
#RemoteAssistance¦0¦0¦1¦¦Bloquear a Assistência Remota¦Ninguém consegue ver ou controlar o PC por convite de ajuda do Windows.¦Proteção e acesso
+S¦M¦System\CurrentControlSet\Control\Remote Assistance¦fAllowToGetHelp¦DWORD¦0
-D¦M¦System\CurrentControlSet\Control\Remote Assistance¦fAllowToGetHelp
#RemoteRegistry¦0¦0¦1¦¦Registro fechado para a rede¦Outros computadores deixam de acessar o Registro deste PC.¦Proteção e acesso
+V¦RemoteRegistry¦4
-V¦RemoteRegistry¦3
#ServiceHostSplitting¦0¦1¦0¦R¦Agrupar os serviços do Windows¦Reúne serviços em menos processos e economiza um pouco de RAM. Uma falha pode derrubar vários de uma vez.¦Desempenho do sistema
+S¦M¦SYSTEM\CurrentControlSet\Control¦SvcHostSplitThresholdInKB¦DWORD¦@RAM
-S¦M¦SYSTEM\CurrentControlSet\Control¦SvcHostSplitThresholdInKB¦DWORD¦3670016
#TaskTimeouts¦0¦2¦0¦¦Desligar sem esperar travados¦Programas que não respondem são fechados na hora de desligar. Trabalho não salvo pode ser perdido.¦Desempenho do sistema
+S¦U¦Control Panel\Desktop¦AutoEndTasks¦SZ¦1
+S¦U¦Control Panel\Desktop¦HungAppTimeout¦SZ¦1000
+S¦U¦Control Panel\Desktop¦WaitToKillAppTimeout¦SZ¦2000
+S¦U¦Control Panel\Desktop¦LowLevelHooksTimeout¦SZ¦1000
-D¦U¦Control Panel\Desktop¦AutoEndTasks
-D¦U¦Control Panel\Desktop¦HungAppTimeout
-D¦U¦Control Panel\Desktop¦WaitToKillAppTimeout
-D¦U¦Control Panel\Desktop¦LowLevelHooksTimeout
#ServiceTimeouts¦0¦1¦0¦R¦Encerrar serviços mais rápido¦Cada serviço tem 2 segundos para fechar ao desligar. Pouco tempo para bancos de dados e programas parecidos.¦Desempenho do sistema
+S¦M¦SYSTEM\CurrentControlSet\Control¦WaitToKillServiceTimeout¦SZ¦2000
-D¦M¦SYSTEM\CurrentControlSet\Control¦WaitToKillServiceTimeout
#CopyMoveContextMenu¦0¦3¦0¦E¦Copiar e mover pelo botão direito¦Acrescenta as opções Copiar para a pasta e Mover para a pasta.¦Explorador e menus
+S¦M¦SOFTWARE\Classes\AllFilesystemObjects\shellex\ContextMenuHandlers\Copy To¦¦SZ¦{C2FBB630-2971-11D1-A18C-00C04FD75D13}
+S¦M¦SOFTWARE\Classes\AllFilesystemObjects\shellex\ContextMenuHandlers\Move To¦¦SZ¦{C2FBB631-2971-11D1-A18C-00C04FD75D13}
-X¦M¦SOFTWARE\Classes\AllFilesystemObjects\shellex\ContextMenuHandlers\Copy To
-X¦M¦SOFTWARE\Classes\AllFilesystemObjects\shellex\ContextMenuHandlers\Move To
#WPBT¦0¦0¦1¦R¦Barrar programas da placa-mãe¦Impede que o fabricante instale programas pela BIOS quando o Windows liga (WPBT).¦Proteção e acesso
+S¦M¦SYSTEM\CurrentControlSet\Control\Session Manager¦DisableWpbtExecution¦DWORD¦1
-S¦M¦SYSTEM\CurrentControlSet\Control\Session Manager¦DisableWpbtExecution¦DWORD¦0
#LegacyBootMenu¦0¦2¦0¦¦Menu de inicialização clássico¦Troca a tela azul de opções pelo menu de texto e devolve o acesso por F8.¦Desempenho do sistema
+C¦bcdedit.exe¦/set bootmenupolicy legacy¦
-C¦bcdedit.exe¦/set bootmenupolicy standard¦
#SystemRestore¦0¦2¦0¦¦Desligar os pontos de restauração¦Não cria mais pontos de restauração. Os que já existem não são apagados pelo Vértice.¦Proteção e acesso
+S¦M¦SOFTWARE\Policies\Microsoft\Windows NT\SystemRestore¦DisableSR¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\Windows NT\SystemRestore¦DisableConfig¦DWORD¦1
-D¦M¦SOFTWARE\Policies\Microsoft\Windows NT\SystemRestore¦DisableSR
-D¦M¦SOFTWARE\Policies\Microsoft\Windows NT\SystemRestore¦DisableConfig
#Cortana¦0¦0¦1¦¦Pesquisa sem Cortana e sem nuvem¦Desliga a assistente, o histórico e as buscas na internet feitas pelo menu Iniciar.¦Loja, pesquisa e drivers
+S¦U¦Software\Microsoft\Windows\CurrentVersion\SearchSettings¦IsDeviceSearchHistoryEnabled¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Search¦AllowCortana¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Search¦DisableWebSearch¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Search¦ConnectedSearchUseWeb¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Search¦ConnectedSearchUseWebOverMeteredConnections¦DWORD¦0
+S¦U¦SOFTWARE\Microsoft\Windows\CurrentVersion\Search¦HistoryViewEnabled¦DWORD¦0
+S¦U¦SOFTWARE\Microsoft\Windows\CurrentVersion\Search¦DeviceHistoryEnabled¦DWORD¦0
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Search¦AllowSearchToUseLocation¦DWORD¦0
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Search¦BingSearchEnabled¦DWORD¦0
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Search¦CortanaConsent¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Search¦AllowCloudSearch¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Search¦AllowCortanaAboveLock¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Search¦AllowCortanaInAAD¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Search¦AllowCortanaInAADPathOOBE¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Search¦AllowSearchToUseLocation¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Search¦ConnectedSearchPrivacy¦DWORD¦3
+S¦M¦SOFTWARE\Microsoft\Speech_OneCore\Preferences¦VoiceActivationEnableAboveLockscreen¦DWORD¦0
-S¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Search¦AllowCortana¦DWORD¦1
-S¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Search¦DisableWebSearch¦DWORD¦0
-S¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Search¦ConnectedSearchUseWeb¦DWORD¦1
-S¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Search¦ConnectedSearchUseWebOverMeteredConnections¦DWORD¦1
-S¦U¦SOFTWARE\Microsoft\Windows\CurrentVersion\Search¦HistoryViewEnabled¦DWORD¦1
-S¦U¦SOFTWARE\Microsoft\Windows\CurrentVersion\Search¦DeviceHistoryEnabled¦DWORD¦1
-S¦U¦Software\Microsoft\Windows\CurrentVersion\Search¦AllowSearchToUseLocation¦DWORD¦1
-S¦U¦Software\Microsoft\Windows\CurrentVersion\Search¦BingSearchEnabled¦DWORD¦1
-S¦U¦Software\Microsoft\Windows\CurrentVersion\Search¦CortanaConsent¦DWORD¦1
-S¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Search¦AllowCloudSearch¦DWORD¦1
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Search¦AllowCortanaAboveLock
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Search¦AllowCortanaInAAD
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Search¦AllowCortanaInAADPathOOBE
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Search¦AllowSearchToUseLocation
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Search¦ConnectedSearchPrivacy
-D¦M¦SOFTWARE\Microsoft\Speech_OneCore\Preferences¦VoiceActivationEnableAboveLockscreen
#StoreUpdates¦0¦1¦0¦¦Store sem atualização automática¦Você passa a atualizar os aplicativos da loja à mão. Atrasar demais deixa falhas abertas.¦Loja, pesquisa e drivers
+S¦U¦Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦SilentInstalledAppsEnabled¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\CloudContent¦DisableSoftLanding¦DWORD¦1
+S¦U¦Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦PreInstalledAppsEnabled¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\CloudContent¦DisableWindowsConsumerFeatures¦DWORD¦1
+S¦U¦Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦OemPreInstalledAppsEnabled¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\WindowsStore¦AutoDownload¦DWORD¦2
+S¦U¦SOFTWARE\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦ContentDeliveryAllowed¦DWORD¦0
+S¦U¦SOFTWARE\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦SubscribedContentEnabled¦DWORD¦0
+S¦U¦SOFTWARE\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦FeatureManagementEnabled¦DWORD¦0
+S¦U¦SOFTWARE\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦RemediationRequired¦DWORD¦0
+S¦U¦SOFTWARE\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦PreInstalledAppsEverEnabled¦DWORD¦0
+S¦U¦Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦SubscribedContent-280815Enabled¦DWORD¦0
+S¦U¦Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦SubscribedContent-314563Enabled¦DWORD¦0
+S¦U¦Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦SubscribedContent-202914Enabled¦DWORD¦0
+S¦U¦Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦SubscribedContent-280810Enabled¦DWORD¦0
+S¦U¦Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦SubscribedContent-280811Enabled¦DWORD¦0
-D¦U¦Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦SilentInstalledAppsEnabled
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\CloudContent¦DisableSoftLanding
-D¦U¦Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦PreInstalledAppsEnabled
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\CloudContent¦DisableWindowsConsumerFeatures
-D¦U¦Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦OemPreInstalledAppsEnabled
-D¦M¦SOFTWARE\Policies\Microsoft\WindowsStore¦AutoDownload
-D¦U¦SOFTWARE\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦ContentDeliveryAllowed
-D¦U¦SOFTWARE\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦SubscribedContentEnabled
-D¦U¦SOFTWARE\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦FeatureManagementEnabled
-D¦U¦SOFTWARE\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦RemediationRequired
-D¦U¦SOFTWARE\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦PreInstalledAppsEverEnabled
-D¦U¦Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦SubscribedContent-280815Enabled
-D¦U¦Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦SubscribedContent-314563Enabled
-D¦U¦Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦SubscribedContent-202914Enabled
-D¦U¦Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦SubscribedContent-280810Enabled
-D¦U¦Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦SubscribedContent-280811Enabled
#SmartScreen¦0¦2¦0¦¦Desligar o alerta de arquivos suspeitos¦Desliga o SmartScreen, que avisa sobre programas perigosos, e os avisos de segurança. Aumenta o risco de vírus.¦Proteção e acesso
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Policies\Attachments¦SaveZoneInformation¦DWORD¦1
+S¦M¦Software\Microsoft\Windows\CurrentVersion\Policies\Attachments¦ScanWithAntiVirus¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\System¦ShellSmartScreenLevel¦SZ¦Warn
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\System¦EnableSmartScreen¦DWORD¦0
+S¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer¦SmartScreenEnabled¦SZ¦Off
+S¦M¦SOFTWARE\Microsoft\Internet Explorer\PhishingFilter¦EnabledV9¦DWORD¦0
+S¦U¦Software\Microsoft\Windows\CurrentVersion\AppHost¦PreventOverride¦DWORD¦0
+S¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\Notifications\Settings\Windows.SystemToast.SecurityAndMaintenance¦Enabled¦DWORD¦0
-S¦U¦Software\Microsoft\Windows\CurrentVersion\Policies\Attachments¦SaveZoneInformation¦DWORD¦2
-S¦M¦Software\Microsoft\Windows\CurrentVersion\Policies\Attachments¦ScanWithAntiVirus¦DWORD¦2
-S¦M¦SOFTWARE\Policies\Microsoft\Windows\System¦EnableSmartScreen¦DWORD¦1
-S¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer¦SmartScreenEnabled¦SZ¦On
-S¦M¦SOFTWARE\Microsoft\Internet Explorer\PhishingFilter¦EnabledV9¦DWORD¦1
-D¦U¦Software\Microsoft\Windows\CurrentVersion\AppHost¦PreventOverride
#Drivers¦0¦2¦0¦¦Drivers só quando você quiser¦O Windows Update deixa de instalar drivers. Você passa a baixá-los do fabricante.¦Loja, pesquisa e drivers
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦ExcludeWUDriversInQualityUpdate¦DWORD¦1
+S¦M¦SOFTWARE\Microsoft\WindowsUpdate\UX\Settings¦ExcludeWUDriversInQualityUpdate¦DWORD¦1
+S¦M¦SOFTWARE\Microsoft\PolicyManager\default\Update\ExcludeWUDriversInQualityUpdate¦value¦DWORD¦1
+S¦M¦SOFTWARE\Microsoft\PolicyManager\default\Update¦ExcludeWUDriversInQualityUpdate¦DWORD¦1
+S¦M¦SOFTWARE\Microsoft\PolicyManager\current\device\Update¦ExcludeWUDriversInQualityUpdate¦DWORD¦1
+S¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\Device Metadata¦PreventDeviceMetadataFromNetwork¦DWORD¦1
+S¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\DriverSearching¦SearchOrderConfig¦DWORD¦0
+S¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\DriverSearching¦DontSearchWindowsUpdate¦DWORD¦1
-S¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦ExcludeWUDriversInQualityUpdate¦DWORD¦0
-S¦M¦SOFTWARE\Microsoft\WindowsUpdate\UX\Settings¦ExcludeWUDriversInQualityUpdate¦DWORD¦0
-S¦M¦SOFTWARE\Microsoft\PolicyManager\default\Update\ExcludeWUDriversInQualityUpdate¦value¦DWORD¦0
-S¦M¦SOFTWARE\Microsoft\PolicyManager\default\Update¦ExcludeWUDriversInQualityUpdate¦DWORD¦0
-S¦M¦SOFTWARE\Microsoft\PolicyManager\current\device\Update¦ExcludeWUDriversInQualityUpdate¦DWORD¦0
-S¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\Device Metadata¦PreventDeviceMetadataFromNetwork¦DWORD¦0
-S¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\DriverSearching¦SearchOrderConfig¦DWORD¦1
-S¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\DriverSearching¦DontSearchWindowsUpdate¦DWORD¦0
#AdvertisingID¦1¦0¦1¦¦Apagar o identificador de anúncios¦Os aplicativos perdem o código usado para mostrar propaganda baseada no que você faz.¦Anúncios e sugestões
+S¦U¦Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo¦Enabled¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\AdvertisingInfo¦DisabledByGroupPolicy¦DWORD¦1
-S¦U¦Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo¦Enabled¦DWORD¦1
-S¦M¦SOFTWARE\Policies\Microsoft\Windows\AdvertisingInfo¦DisabledByGroupPolicy¦DWORD¦0
#BluetoothAdvertising¦1¦0¦1¦¦Bluetooth discreto¦O PC deixa de anunciar a presença dele para aparelhos próximos.¦Localização e aparelhos
+S¦M¦SOFTWARE\Microsoft\PolicyManager\current\device\Bluetooth¦AllowAdvertising¦DWORD¦0
-S¦M¦SOFTWARE\Microsoft\PolicyManager\current\device\Bluetooth¦AllowAdvertising¦DWORD¦1
#NewsAndInterests¦1¦0¦1¦¦Barra sem notícias e clima¦Remove o painel Notícias e Interesses da barra de tarefas.¦Anúncios e sugestões
+S¦M¦SOFTWARE\Policies\Microsoft\Dsh¦AllowNewsAndInterests¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Feeds¦EnableFeeds¦DWORD¦0
-S¦M¦SOFTWARE\Policies\Microsoft\Dsh¦AllowNewsAndInterests¦DWORD¦1
-S¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Feeds¦EnableFeeds¦DWORD¦1
#SpotlightFeatures¦1¦0¦1¦¦Tela de bloqueio sem propaganda¦Tira as sugestões e o conteúdo promocional do Destaque do Windows.¦Anúncios e sugestões
+S¦U¦Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦RotatingLockScreenOverlayEnabled¦DWORD¦0
+S¦U¦Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦RotatingLockScreenEnabled¦DWORD¦0
+S¦U¦Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦DisableWindowsSpotlightFeatures¦DWORD¦1
+S¦U¦Software\Policies\Microsoft\Windows\CloudContent¦ConfigureWindowsSpotlight¦DWORD¦2
+S¦A¦.DEFAULT\Software\Policies\Microsoft\Windows\CloudContent¦ConfigureWindowsSpotlight¦DWORD¦2
+S¦U¦Software\Policies\Microsoft\Windows\CloudContent¦DisableThirdPartySuggestions¦DWORD¦1
+S¦A¦.DEFAULT\Software\Policies\Microsoft\Windows\CloudContent¦DisableThirdPartySuggestions¦DWORD¦1
+S¦U¦Software\Policies\Microsoft\Windows\CloudContent¦DisableWindowsSpotlightWindowsWelcomeExperience¦DWORD¦1
+S¦A¦.DEFAULT\Software\Policies\Microsoft\Windows\CloudContent¦DisableWindowsSpotlightWindowsWelcomeExperience¦DWORD¦1
+S¦U¦Software\Policies\Microsoft\Windows\CloudContent¦DisableWindowsSpotlightOnActionCenter¦DWORD¦1
+S¦U¦Software\Policies\Microsoft\Windows\CloudContent¦DisableWindowsSpotlightOnSettings¦DWORD¦1
+S¦U¦Software\Policies\Microsoft\Windows\CloudContent¦DisableWindowsSpotlightFeatures¦DWORD¦1
+S¦A¦.DEFAULT\Software\Policies\Microsoft\Windows\CloudContent¦DisableWindowsSpotlightFeatures¦DWORD¦1
+S¦U¦Software\Policies\Microsoft\Windows\CloudContent¦IncludeEnterpriseSpotlight¦DWORD¦0
-S¦U¦Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦RotatingLockScreenOverlayEnabled¦DWORD¦1
-S¦U¦Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦RotatingLockScreenEnabled¦DWORD¦1
-S¦U¦Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦DisableWindowsSpotlightFeatures¦DWORD¦0
-D¦U¦Software\Policies\Microsoft\Windows\CloudContent¦ConfigureWindowsSpotlight
-D¦A¦.DEFAULT\Software\Policies\Microsoft\Windows\CloudContent¦ConfigureWindowsSpotlight
-D¦U¦Software\Policies\Microsoft\Windows\CloudContent¦DisableThirdPartySuggestions
-D¦A¦.DEFAULT\Software\Policies\Microsoft\Windows\CloudContent¦DisableThirdPartySuggestions
-D¦U¦Software\Policies\Microsoft\Windows\CloudContent¦DisableWindowsSpotlightWindowsWelcomeExperience
-D¦A¦.DEFAULT\Software\Policies\Microsoft\Windows\CloudContent¦DisableWindowsSpotlightWindowsWelcomeExperience
-D¦U¦Software\Policies\Microsoft\Windows\CloudContent¦DisableWindowsSpotlightOnActionCenter
-D¦U¦Software\Policies\Microsoft\Windows\CloudContent¦DisableWindowsSpotlightOnSettings
-D¦U¦Software\Policies\Microsoft\Windows\CloudContent¦DisableWindowsSpotlightFeatures
-D¦A¦.DEFAULT\Software\Policies\Microsoft\Windows\CloudContent¦DisableWindowsSpotlightFeatures
-D¦U¦Software\Policies\Microsoft\Windows\CloudContent¦IncludeEnterpriseSpotlight
#TailoredExperiences¦1¦0¦1¦¦Sem ofertas baseadas no seu uso¦A Microsoft deixa de usar os dados de diagnóstico para escolher dicas e anúncios.¦Anúncios e sugestões
+S¦U¦Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦DisableTailoredExperiencesWithDiagnosticData¦DWORD¦1
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Privacy¦TailoredExperiencesWithDiagnosticDataEnabled¦DWORD¦0
+S¦A¦.DEFAULT\Software\Microsoft\Windows\CurrentVersion\Privacy¦TailoredExperiencesWithDiagnosticDataEnabled¦DWORD¦0
-S¦U¦Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager¦DisableTailoredExperiencesWithDiagnosticData¦DWORD¦0
-S¦U¦Software\Microsoft\Windows\CurrentVersion\Privacy¦TailoredExperiencesWithDiagnosticDataEnabled¦DWORD¦1
-S¦A¦.DEFAULT\Software\Microsoft\Windows\CurrentVersion\Privacy¦TailoredExperiencesWithDiagnosticDataEnabled¦DWORD¦1
#CloudOptimizedContent¦1¦0¦1¦¦Sem conteúdo vindo da nuvem¦O Windows para de buscar sugestões e atalhos promocionais na internet.¦Anúncios e sugestões
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\CloudContent¦DisableCloudOptimizedContent¦DWORD¦1
-S¦M¦SOFTWARE\Policies\Microsoft\Windows\CloudContent¦DisableCloudOptimizedContent¦DWORD¦0
#FeedbackNotifications¦1¦0¦1¦¦Sem pedidos de opinião¦O Windows deixa de perguntar o que você achou dele.¦Anúncios e sugestões
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\DataCollection¦DoNotShowFeedbackNotifications¦DWORD¦1
-S¦M¦SOFTWARE\Policies\Microsoft\Windows\DataCollection¦DoNotShowFeedbackNotifications¦DWORD¦0
#TelemetryServices¦1¦2¦0¦¦Cortar a coleta do Windows¦Para os serviços, as tarefas e as políticas de telemetria. Também desliga a compatibilidade que alguns jogos antigos usam.¦Coleta de dados
+V¦DiagTrack¦4
+V¦diagnosticshub.standardcollector.service¦4
+V¦dmwappushservice¦4
+V¦DcpSvc¦4
+V¦WdiServiceHost¦4
+V¦WdiSystemHost¦4
+V¦TrkWks¦4
+V¦MapsBroker¦4
+V¦whesvc¦4
+V¦AppInventory¦4
+V¦InventorySvc¦4
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\AppCompat¦DisableEngine¦DWORD¦1
+S¦M¦SOFTWARE\Wow6432Node\Policies\Microsoft\Windows\AppCompat¦DisableEngine¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\AppCompat¦SbEnable¦DWORD¦0
+S¦M¦SOFTWARE\Wow6432Node\Policies\Microsoft\Windows\AppCompat¦SbEnable¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\AppCompat¦AITEnable¦DWORD¦0
+S¦M¦SOFTWARE\Wow6432Node\Policies\Microsoft\Windows\AppCompat¦AITEnable¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\AppCompat¦DisableInventory¦DWORD¦1
+S¦M¦SOFTWARE\Wow6432Node\Policies\Microsoft\Windows\AppCompat¦DisableInventory¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\AppCompat¦DisablePCA¦DWORD¦1
+S¦M¦SOFTWARE\Wow6432Node\Policies\Microsoft\Windows\AppCompat¦DisablePCA¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\AppCompat¦DisableUAR¦DWORD¦1
+S¦M¦SOFTWARE\Wow6432Node\Policies\Microsoft\Windows\AppCompat¦DisableUAR¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\DataCollection¦AllowTelemetry¦DWORD¦0
+S¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\DataCollection¦AllowTelemetry¦DWORD¦0
+S¦M¦SOFTWARE\Microsoft\PolicyManager\default\System\AllowTelemetry¦value¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\SQMClient\Windows¦CEIPEnable¦DWORD¦0
+S¦U¦Software\Microsoft\Siuf\Rules¦NumberOfSIUFInPeriod¦DWORD¦0
+S¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\Device Metadata¦PreventDeviceMetadataFromNetwork¦DWORD¦1
+S¦M¦SYSTEM\CurrentControlSet\Control\WMI\AutoLogger\SQMLogger¦Start¦DWORD¦0
+S¦M¦SOFTWARE\Microsoft\PolicyManager\current\device\System¦AllowExperimentation¦DWORD¦0
+S¦M¦SYSTEM\CurrentControlSet\Control\WMI\Autologger\Diagtrack-Listener¦Start¦DWORD¦0
+S¦M¦SYSTEM\CurrentControlSet\Control\WMI\Autologger\SetupPlatformTel¦Start¦DWORD¦0
+S¦M¦Software\Policies\Microsoft\Windows\DataCollection¦AllowCommercialDataPipeline¦DWORD¦0
+S¦M¦Software\Policies\Microsoft\Windows\DataCollection¦AllowDeviceNameInTelemetry¦DWORD¦0
+S¦M¦Software\Policies\Microsoft\Windows\DataCollection¦DisableEnterpriseAuthProxy¦DWORD¦1
+S¦M¦Software\Policies\Microsoft\Windows\DataCollection¦MicrosoftEdgeDataOptIn¦DWORD¦0
+S¦M¦Software\Policies\Microsoft\Windows\DataCollection¦DisableTelemetryOptInChangeNotification¦DWORD¦1
+S¦M¦Software\Policies\Microsoft\Windows\DataCollection¦DisableTelemetryOptInSettingsUx¦DWORD¦1
+S¦M¦Software\Policies\Microsoft\Windows\PreviewBuilds¦EnableConfigFlighting¦DWORD¦0
+S¦M¦Software\Policies\Microsoft\Windows\DataCollection¦LimitDiagnosticLogCollection¦DWORD¦1
+S¦M¦Software\Policies\Microsoft\Windows\DataCollection¦LimitDumpCollection¦DWORD¦1
+S¦M¦Software\Policies\Microsoft\Windows\DataCollection¦LimitEnhancedDiagnosticDataWindowsAnalytics¦DWORD¦0
+S¦M¦Software\Policies\Microsoft\Windows\DataCollection¦AllowBuildPreview¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\AppV\CEIP¦CEIPEnable¦DWORD¦0
+S¦M¦Software\Policies\Microsoft\Internet Explorer\SQM¦DisableCustomerImprovementProgram¦DWORD¦1
+S¦M¦Software\Policies\Microsoft\Messenger\Client¦CEIP¦DWORD¦2
+P¦if (-not (Get-NetFirewallRule -DisplayName 'Block-Unified-Telemetry-Client' -ErrorAction SilentlyContinue)) { New-NetFirewallRule -DisplayName 'Block-Unified-Telemetry-Client' -Direction Outbound -Action Block -Program '%SystemRoot%\system32\svchost.exe' -Service 'DiagTrack' -Profile Any }
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\System¦RSoPLogging¦DWORD¦0
+T¦\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser¦0
+T¦\Microsoft\Windows\Application Experience\ProgramDataUpdater¦0
+T¦\Microsoft\Windows\Autochk\Proxy¦0
+T¦\Microsoft\Windows\Customer Experience Improvement Program\Consolidator¦0
+T¦\Microsoft\Windows\Customer Experience Improvement Program\UsbCeip¦0
+T¦\Microsoft\Windows\Customer Experience Improvement Program\BthSQM¦0
+T¦\Microsoft\Windows\DiskDiagnostic\Microsoft-Windows-DiskDiagnosticDataCollector¦0
+T¦\Microsoft\Windows\Feedback\Siuf\DmClient¦0
+T¦\Microsoft\Windows\Feedback\Siuf\DmClientOnScenarioDownload¦0
-V¦DiagTrack¦2
-V¦diagnosticshub.standardcollector.service¦2
-V¦dmwappushservice¦2
-V¦DcpSvc¦2
-V¦WdiServiceHost¦2
-V¦WdiSystemHost¦2
-V¦TrkWks¦2
-V¦MapsBroker¦2
-V¦whesvc¦2
-V¦AppInventory¦2
-V¦InventorySvc¦2
-D¦U¦SOFTWARE\Policies\Microsoft\Windows\DataCollection¦AllowTelemetry
-D¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\DataCollection¦AllowTelemetry
-D¦M¦SOFTWARE\Microsoft\PolicyManager\default\System\AllowTelemetry¦value
-S¦M¦SOFTWARE\Policies\Microsoft\SQMClient\Windows¦CEIPEnable¦DWORD¦1
-S¦M¦SYSTEM\CurrentControlSet\Control\WMI\Autologger\Diagtrack-Listener¦Start¦DWORD¦1
-S¦M¦SYSTEM\CurrentControlSet\Control\WMI\Autologger\SetupPlatformTel¦Start¦DWORD¦1
-S¦M¦SYSTEM\CurrentControlSet\Control\WMI\AutoLogger\SQMLogger¦Start¦DWORD¦1
-D¦M¦Software\Policies\Microsoft\Windows\DataCollection¦AllowCommercialDataPipeline
-D¦M¦Software\Policies\Microsoft\Windows\DataCollection¦AllowDeviceNameInTelemetry
-D¦M¦Software\Policies\Microsoft\Windows\DataCollection¦DisableEnterpriseAuthProxy
-D¦M¦Software\Policies\Microsoft\Windows\DataCollection¦MicrosoftEdgeDataOptIn
-D¦M¦Software\Policies\Microsoft\Windows\DataCollection¦DisableTelemetryOptInChangeNotification
-D¦M¦Software\Policies\Microsoft\Windows\DataCollection¦DisableTelemetryOptInSettingsUx
-D¦M¦Software\Policies\Microsoft\Windows\DataCollection¦LimitDiagnosticLogCollection
-D¦M¦Software\Policies\Microsoft\Windows\DataCollection¦LimitDumpCollection
-D¦M¦Software\Policies\Microsoft\Windows\DataCollection¦LimitEnhancedDiagnosticDataWindowsAnalytics
-D¦M¦Software\Policies\Microsoft\Windows\DataCollection¦AllowBuildPreview
-D¦M¦SOFTWARE\Policies\Microsoft\AppV\CEIP¦CEIPEnable
-D¦M¦Software\Policies\Microsoft\Internet Explorer\SQM¦DisableCustomerImprovementProgram
-D¦M¦Software\Policies\Microsoft\Messenger\Client¦CEIP
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\System¦RSoPLogging
-T¦\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser¦1
-T¦\Microsoft\Windows\Application Experience\ProgramDataUpdater¦1
-T¦\Microsoft\Windows\Autochk\Proxy¦1
-T¦\Microsoft\Windows\Customer Experience Improvement Program\Consolidator¦1
-T¦\Microsoft\Windows\Customer Experience Improvement Program\UsbCeip¦1
-T¦\Microsoft\Windows\Customer Experience Improvement Program\BthSQM¦1
-T¦\Microsoft\Windows\DiskDiagnostic\Microsoft-Windows-DiskDiagnosticDataCollector¦1
-T¦\Microsoft\Windows\Feedback\Siuf\DmClient¦1
-T¦\Microsoft\Windows\Feedback\Siuf\DmClientOnScenarioDownload¦1
-P¦Get-NetFirewallRule -DisplayName 'Block-Unified-Telemetry-Client' -ErrorAction SilentlyContinue | Remove-NetFirewallRule
#EdgeTelemetry¦1¦0¦1¦¦Edge sem coleta¦Para os relatórios, as sugestões e a execução escondida do Edge. Atualizações e proteção continuam.¦Coleta de dados
+S¦M¦SOFTWARE\Policies\Microsoft\Edge¦PersonalizationReportingEnabled¦DWORD¦0
+S¦U¦SOFTWARE\Policies\Microsoft\Edge¦PersonalizationReportingEnabled¦DWORD¦0
+S¦U¦SOFTWARE\Policies\Microsoft\Edge¦UserFeedbackAllowed¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Edge¦UserFeedbackAllowed¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Edge¦MetricsReportingEnabled¦DWORD¦0
+S¦U¦SOFTWARE\Policies\Microsoft\Edge¦MetricsReportingEnabled¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\MicrosoftEdge\BooksLibrary¦EnableExtendedBooksTelemetry¦DWORD¦0
+S¦U¦SOFTWARE\Policies\Microsoft\MicrosoftEdge\BooksLibrary¦EnableExtendedBooksTelemetry¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Edge¦SpotlightExperiencesAndRecommendationsEnabled¦DWORD¦0
+S¦U¦SOFTWARE\Policies\Microsoft\Edge¦SpotlightExperiencesAndRecommendationsEnabled¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Edge¦StartupBoostEnabled¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Edge¦BackgroundModeEnabled¦DWORD¦0
-D¦M¦SOFTWARE\Policies\Microsoft\Edge¦MetricsReportingEnabled
-D¦U¦SOFTWARE\Policies\Microsoft\Edge¦MetricsReportingEnabled
-D¦M¦SOFTWARE\Policies\Microsoft\MicrosoftEdge\BooksLibrary¦EnableExtendedBooksTelemetry
-D¦U¦SOFTWARE\Policies\Microsoft\MicrosoftEdge\BooksLibrary¦EnableExtendedBooksTelemetry
-D¦M¦SOFTWARE\Policies\Microsoft\Edge¦PersonalizationReportingEnabled
-D¦M¦SOFTWARE\Policies\Microsoft\Edge¦UserFeedbackAllowed
-D¦U¦SOFTWARE\Policies\Microsoft\Edge¦PersonalizationReportingEnabled
-D¦U¦SOFTWARE\Policies\Microsoft\Edge¦UserFeedbackAllowed
-D¦M¦SOFTWARE\Policies\Microsoft\Edge¦SpotlightExperiencesAndRecommendationsEnabled
-D¦U¦SOFTWARE\Policies\Microsoft\Edge¦SpotlightExperiencesAndRecommendationsEnabled
-D¦M¦SOFTWARE\Policies\Microsoft\Edge¦StartupBoostEnabled
-D¦M¦SOFTWARE\Policies\Microsoft\Edge¦BackgroundModeEnabled
#VisualStudioTelemetry¦1¦0¦1¦¦Visual Studio sem coleta¦O editor deixa de enviar dados de uso para a Microsoft.¦Coleta de dados
+S¦U¦Software\Microsoft\VisualStudio\Telemetry¦TurnOffSwitch¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\VisualStudio\Feedback¦DisableFeedbackDialog¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\VisualStudio\Feedback¦DisableEmailInput¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\VisualStudio\Feedback¦DisableScreenshotCapture¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\VisualStudio\SQM¦OptIn¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\VisualStudio\Setup¦ConcurrentDownloads¦DWORD¦2
+S¦M¦SOFTWARE\Microsoft\VSCommon\14.0\SQM¦OptIn¦DWORD¦0
+S¦M¦SOFTWARE\Microsoft\VSCommon\15.0\SQM¦OptIn¦DWORD¦0
+S¦M¦SOFTWARE\Microsoft\VSCommon\16.0\SQM¦OptIn¦DWORD¦0
+V¦VSStandardCollectorService150¦4
-D¦U¦Software\Microsoft\VisualStudio\Telemetry¦TurnOffSwitch
-D¦M¦SOFTWARE\Policies\Microsoft\VisualStudio\Feedback¦DisableFeedbackDialog
-D¦M¦SOFTWARE\Policies\Microsoft\VisualStudio\Feedback¦DisableEmailInput
-D¦M¦SOFTWARE\Policies\Microsoft\VisualStudio\Feedback¦DisableScreenshotCapture
-D¦M¦SOFTWARE\Policies\Microsoft\VisualStudio\SQM¦OptIn
-D¦M¦SOFTWARE\Policies\Microsoft\VisualStudio\Setup¦ConcurrentDownloads
-D¦M¦SOFTWARE\Microsoft\VSCommon\14.0\SQM¦OptIn
-D¦M¦SOFTWARE\Microsoft\VSCommon\15.0\SQM¦OptIn
-D¦M¦SOFTWARE\Microsoft\VSCommon\16.0\SQM¦OptIn
-V¦VSStandardCollectorService150¦3
#NvidiaTelemetry¦1¦0¦1¦¦Driver da NVIDIA sem coleta¦Para o serviço e as tarefas de telemetria que vinham com drivers mais antigos.¦Coleta de dados
+V¦NvTelemetryContainer¦4
+T¦\NvTmRepOnLogon_{B2FE1952-0186-46C3-BAEC-A80AA35AC5B8}¦0
+T¦\NvTmRep_{B2FE1952-0186-46C3-BAEC-A80AA35AC5B8}¦0
+T¦\NvTmMon_{B2FE1952-0186-46C3-BAEC-A80AA35AC5B8}¦0
-V¦NvTelemetryContainer¦2
-T¦\NvTmRepOnLogon_{B2FE1952-0186-46C3-BAEC-A80AA35AC5B8}¦1
-T¦\NvTmRep_{B2FE1952-0186-46C3-BAEC-A80AA35AC5B8}¦1
-T¦\NvTmMon_{B2FE1952-0186-46C3-BAEC-A80AA35AC5B8}¦1
#ChromeTelemetry¦1¦0¦1¦¦Chrome sem coleta¦O navegador deixa de enviar estatísticas e relatórios de uso para o Google.¦Coleta de dados
+S¦M¦SOFTWARE\Policies\Google\Chrome¦MetricsReportingEnabled¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Google\Chrome¦ChromeCleanupReportingEnabled¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Google\Chrome¦ChromeCleanupEnabled¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Google\Chrome¦UserFeedbackAllowed¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Google\Chrome¦DeviceMetricsReportingEnabled¦DWORD¦0
-D¦M¦SOFTWARE\Policies\Google\Chrome¦MetricsReportingEnabled
-D¦M¦SOFTWARE\Policies\Google\Chrome¦ChromeCleanupReportingEnabled
-D¦M¦SOFTWARE\Policies\Google\Chrome¦ChromeCleanupEnabled
-D¦M¦SOFTWARE\Policies\Google\Chrome¦UserFeedbackAllowed
-D¦M¦SOFTWARE\Policies\Google\Chrome¦DeviceMetricsReportingEnabled
#FirefoxTelemetry¦1¦0¦1¦¦Firefox sem coleta¦O navegador deixa de enviar estatísticas de uso para a Mozilla.¦Coleta de dados
+S¦M¦SOFTWARE\Policies\Mozilla\Firefox¦DisableTelemetry¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Mozilla\Firefox¦DisableDefaultBrowserAgent¦DWORD¦1
+T¦\Mozilla\Firefox Default Browser Agent 308046B0AF4A39CB¦0
+T¦\Mozilla\Firefox Default Browser Agent D2CEEC440E2074BD¦0
-D¦M¦SOFTWARE\Policies\Mozilla\Firefox¦DisableTelemetry
-D¦M¦SOFTWARE\Policies\Mozilla\Firefox¦DisableDefaultBrowserAgent
-T¦\Mozilla\Firefox Default Browser Agent 308046B0AF4A39CB¦1
-T¦\Mozilla\Firefox Default Browser Agent D2CEEC440E2074BD¦1
#DiagnosticsToast¦1¦0¦1¦¦Silenciar o aviso de diagnóstico¦Esconde o lembrete sobre o nível de coleta. Sozinho, não reduz o que é enviado.¦Coleta de dados
+S¦U¦SOFTWARE\Microsoft\Windows\CurrentVersion\Diagnostics\DiagTrack¦ShowedToastAtLevel¦DWORD¦1
+S¦A¦.DEFAULT\SOFTWARE\Microsoft\Windows\CurrentVersion\Diagnostics\DiagTrack¦ShowedToastAtLevel¦DWORD¦1
-S¦U¦SOFTWARE\Microsoft\Windows\CurrentVersion\Diagnostics\DiagTrack¦ShowedToastAtLevel¦DWORD¦0
-S¦A¦.DEFAULT\SOFTWARE\Microsoft\Windows\CurrentVersion\Diagnostics\DiagTrack¦ShowedToastAtLevel¦DWORD¦0
#HandwritingDataSharing¦1¦0¦1¦¦Escrita à mão fica no PC¦As amostras da caneta deixam de ir para a Microsoft. O reconhecimento pode melhorar menos com o tempo.¦Digitação e voz
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\TabletPc¦PreventHandwritingDataSharing¦DWORD¦1
-S¦M¦SOFTWARE\Policies\Microsoft\Windows\TabletPc¦PreventHandwritingDataSharing¦DWORD¦0
#TextInputDataCollection¦1¦0¦1¦¦O que você digita fica no PC¦O Windows deixa de coletar textos digitados para melhorar as sugestões.¦Digitação e voz
+S¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\TextInput¦AllowLinguisticDataCollection¦DWORD¦0
-S¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\TextInput¦AllowLinguisticDataCollection¦DWORD¦1
#InputPersonalization¦1¦0¦1¦¦Não aprender com a sua escrita¦O Windows deixa de montar um dicionário com as palavras que você usa.¦Digitação e voz
+S¦M¦SOFTWARE\Policies\Microsoft\InputPersonalization¦AllowInputPersonalization¦DWORD¦0
-S¦M¦SOFTWARE\Policies\Microsoft\InputPersonalization¦AllowInputPersonalization¦DWORD¦1
#OnlineSpeechPrivacy¦1¦0¦1¦¦Sua voz fica no PC¦Desliga o reconhecimento de fala online. O ditado por voz pode parar de funcionar.¦Digitação e voz
+S¦U¦Software\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy¦HasAccepted¦DWORD¦0
-S¦U¦Software\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy¦HasAccepted¦DWORD¦1
#SafeSearchMode¦1¦3¦0¦¦Pesquisa sem filtro de conteúdo¦Desliga o SafeSearch da busca do Windows. Conteúdo adulto pode aparecer. Evite em PC usado por crianças.¦Pesquisa e histórico
+S¦U¦SOFTWARE\Microsoft\Windows\CurrentVersion\SearchSettings¦SafeSearchMode¦DWORD¦0
-S¦U¦SOFTWARE\Microsoft\Windows\CurrentVersion\SearchSettings¦SafeSearchMode¦DWORD¦1
#ClipboardSync¦1¦1¦0¦¦Copiar e colar só neste PC¦O que você copia deixa de ir para os seus outros aparelhos.¦Contas e sincronização
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\System¦AllowCrossDeviceClipboard¦DWORD¦0
-S¦M¦SOFTWARE\Policies\Microsoft\Windows\System¦AllowCrossDeviceClipboard¦DWORD¦1
#MessageSync¦1¦0¦1¦¦Mensagens só neste PC¦O Windows deixa de guardar cópia das mensagens de texto na nuvem.¦Contas e sincronização
+S¦M¦Software\Policies\Microsoft\Windows\Messaging¦AllowMessageSync¦DWORD¦0
-S¦M¦Software\Policies\Microsoft\Windows\Messaging¦AllowMessageSync¦DWORD¦1
#SettingSync¦1¦1¦0¦¦Senhas e aplicativos só neste PC¦O Windows deixa de levar senhas salvas e dados de aplicativos para outros computadores da sua conta.¦Contas e sincronização
+S¦M¦Software\Policies\Microsoft\Windows\SettingSync¦DisableCredentialsSettingSync¦DWORD¦2
+S¦M¦Software\Policies\Microsoft\Windows\SettingSync¦DisableCredentialsSettingSyncUserOverride¦DWORD¦1
+S¦M¦Software\Policies\Microsoft\Windows\SettingSync¦DisableApplicationSettingSync¦DWORD¦2
+S¦M¦Software\Policies\Microsoft\Windows\SettingSync¦DisableApplicationSettingSyncUserOverride¦DWORD¦1
-S¦M¦Software\Policies\Microsoft\Windows\SettingSync¦DisableCredentialsSettingSync¦DWORD¦0
-S¦M¦Software\Policies\Microsoft\Windows\SettingSync¦DisableCredentialsSettingSyncUserOverride¦DWORD¦0
-S¦M¦Software\Policies\Microsoft\Windows\SettingSync¦DisableApplicationSettingSync¦DWORD¦0
-S¦M¦Software\Policies\Microsoft\Windows\SettingSync¦DisableApplicationSettingSyncUserOverride¦DWORD¦0
#Cdp¦1¦2¦0¦¦Desligar a ligação entre aparelhos¦Corta o compartilhamento por proximidade e recursos que continuam do celular no PC.¦Contas e sincronização
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\System¦EnableCdp¦DWORD¦0
-S¦M¦SOFTWARE\Policies\Microsoft\Windows\System¦EnableCdp¦DWORD¦1
#LocationFeatures¦1¦1¦0¦¦Esconder onde você está¦Desliga a localização em todo o Windows. Mapas, clima e fuso automático perdem a posição.¦Localização e aparelhos
+S¦U¦Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\location¦Value¦SZ¦Deny
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\LocationAndSensors¦DisableLocation¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\LocationAndSensors¦DisableWindowsLocationProvider¦DWORD¦1
-S¦U¦Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\location¦Value¦SZ¦Allow
-S¦M¦SOFTWARE\Policies\Microsoft\Windows\LocationAndSensors¦DisableLocation¦DWORD¦0
-S¦M¦SOFTWARE\Policies\Microsoft\Windows\LocationAndSensors¦DisableWindowsLocationProvider¦DWORD¦0
#Biometrics¦1¦2¦0¦¦Não usar rosto nem digital¦Desliga o login por biometria do Windows Hello. Tenha a senha em mãos antes de ligar.¦Localização e aparelhos
+S¦M¦SOFTWARE\Policies\Microsoft\Biometrics¦Enabled¦DWORD¦0
-D¦M¦SOFTWARE\Policies\Microsoft\Biometrics¦Enabled
#FindMyDevice¦1¦2¦0¦¦Não rastrear este PC¦Desliga o Localizar meu dispositivo. Se o PC for roubado, não dá para ver onde ele está.¦Localização e aparelhos
+S¦M¦SOFTWARE\Policies\Microsoft\FindMyDevice¦AllowFindMyDevice¦DWORD¦0
+S¦M¦SOFTWARE\Microsoft\Settings\FindMyDevice¦LocationSyncEnabled¦DWORD¦0
-S¦M¦SOFTWARE\Policies\Microsoft\FindMyDevice¦AllowFindMyDevice¦DWORD¦1
-S¦M¦SOFTWARE\Microsoft\Settings\FindMyDevice¦LocationSyncEnabled¦DWORD¦1
#VoiceActivation¦1¦0¦1¦¦Microfone sem palavra de ativação¦Nenhum aplicativo fica esperando ser chamado pela voz.¦Digitação e voz
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\AppPrivacy¦LetAppsActivateWithVoice¦DWORD¦2
-S¦M¦SOFTWARE\Policies\Microsoft\Windows\AppPrivacy¦LetAppsActivateWithVoice¦DWORD¦1
#AutomaticRestartSignOn¦1¦1¦0¦¦Pedir senha depois de atualizar¦O Windows não entra sozinho na sua conta quando reinicia por uma atualização.¦Contas e sincronização
+S¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System¦DisableAutomaticRestartSignOn¦DWORD¦1
-S¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System¦DisableAutomaticRestartSignOn¦DWORD¦0
#SMBv1¦1¦0¦1¦R¦Fechar o SMB 1¦Desliga um compartilhamento antigo e inseguro, já usado por vírus. Só faz falta para aparelhos muito velhos.¦Rede e compartilhamento
+S¦M¦SYSTEM\CurrentControlSet\Services\LanmanServer\Parameters¦SMB1¦DWORD¦0
-D¦M¦SYSTEM\CurrentControlSet\Services\LanmanServer\Parameters¦SMB1
#SMBv2¦1¦2¦0¦R¦Não compartilhar arquivos na rede¦Desliga o SMB 2 e 3 neste PC. As pastas e impressoras que ele compartilha somem para os outros.¦Rede e compartilhamento
+S¦M¦SYSTEM\CurrentControlSet\Services\LanmanServer\Parameters¦SMB2¦DWORD¦0
-D¦M¦SYSTEM\CurrentControlSet\Services\LanmanServer\Parameters¦SMB2
#WiFiSense¦1¦0¦1¦¦Não entrar em Wi-Fi aberto sozinho¦O PC só se conecta às redes que você escolher.¦Rede e compartilhamento
+S¦M¦SOFTWARE\Microsoft\WcmSvc\wifinetworkmanager\config¦AutoConnectAllowedOEM¦DWORD¦0
+S¦M¦SOFTWARE\Microsoft\PolicyManager\default\WiFi\AllowAutoConnectToWiFiSenseHotspots¦value¦DWORD¦0
+S¦M¦Software\Microsoft\PolicyManager\default\WiFi\AllowWiFiHotSpotReporting¦value¦DWORD¦0
-D¦M¦SOFTWARE\Microsoft\WcmSvc\wifinetworkmanager\config¦AutoConnectAllowedOEM
-D¦M¦SOFTWARE\Microsoft\PolicyManager\default\WiFi\AllowAutoConnectToWiFiSenseHotspots¦value
-D¦M¦SOFTWARE\Microsoft\PolicyManager\default\WiFi\AllowWiFiHotSpotReporting¦value
#WebSearchResults¦1¦0¦1¦¦Iniciar sem resultados do Bing¦A busca do menu Iniciar mostra só o que está no PC.¦Pesquisa e histórico
+S¦U¦Software\Policies\Microsoft\Windows\Explorer¦DisableSearchBoxSuggestions¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Search¦ConnectedSearchUseWeb¦DWORD¦0
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Search¦BingSearchEnabled¦DWORD¦0
-D¦U¦Software\Policies\Microsoft\Windows\Explorer¦DisableSearchBoxSuggestions
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Search¦ConnectedSearchUseWeb
-D¦U¦Software\Microsoft\Windows\CurrentVersion\Search¦BingSearchEnabled
#AppLaunchTracking¦1¦0¦1¦E¦Não contar os programas abertos¦O menu Iniciar deixa de listar os mais usados.¦Pesquisa e histórico
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced¦Start_TrackProgs¦DWORD¦0
-S¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced¦Start_TrackProgs¦DWORD¦1
#TimelineHistory¦1¦0¦1¦¦Não guardar suas atividades¦O Windows para de registrar o que você abriu e de enviar essa lista para a nuvem.¦Pesquisa e histórico
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\System¦EnableActivityFeed¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\System¦PublishUserActivities¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\System¦UploadUserActivities¦DWORD¦0
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\System¦EnableActivityFeed
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\System¦PublishUserActivities
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\System¦UploadUserActivities
#WindowsTransparency¦2¦3¦0¦¦Janelas sem transparência¦Troca o efeito de vidro por cores sólidas. Alivia um pouco a placa de vídeo.¦Aparência e digitação
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Themes\Personalize¦EnableTransparency¦DWORD¦0
-S¦U¦Software\Microsoft\Windows\CurrentVersion\Themes\Personalize¦EnableTransparency¦DWORD¦1
#WindowsDarkMode¦2¦3¦0¦E¦Tema escuro¦Escurece o Windows e os aplicativos que aceitam o tema.¦Aparência e digitação
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Themes\Personalize¦AppsUseLightTheme¦DWORD¦0
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Themes\Personalize¦SystemUsesLightTheme¦DWORD¦0
-S¦U¦Software\Microsoft\Windows\CurrentVersion\Themes\Personalize¦AppsUseLightTheme¦DWORD¦1
-S¦U¦Software\Microsoft\Windows\CurrentVersion\Themes\Personalize¦SystemUsesLightTheme¦DWORD¦1
#VerboseLogon¦2¦3¦0¦¦Mostrar os passos ao ligar¦O Windows informa o que está fazendo ao entrar e ao desligar. Ajuda a achar lentidão.¦Aparência e digitação
+S¦M¦Software\Microsoft\Windows\CurrentVersion\Policies\System¦VerboseStatus¦DWORD¦1
-S¦M¦Software\Microsoft\Windows\CurrentVersion\Policies\System¦VerboseStatus¦DWORD¦0
#HomeGroup¦2¦0¦1¦¦Desligar o Grupo Doméstico¦Recurso antigo, que não existe nas versões atuais do Windows.¦Serviços do Windows
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\HomeGroup¦DisableHomeGroup¦DWORD¦1
+V¦HomeGroupListener¦4
+V¦HomeGroupProvider¦4
-V¦HomeGroupListener¦2
-V¦HomeGroupProvider¦2
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\HomeGroup¦DisableHomeGroup
#PrintService¦2¦2¦0¦¦Desligar a impressão¦Para o serviço de impressoras. Nada imprime, nem em PDF, enquanto estiver ligado.¦Serviços do Windows
+V¦Spooler¦4
-V¦Spooler¦2
#CompatibilityAssistant¦2¦2¦0¦¦Desligar o ajudante de compatibilidade¦O Windows deixa de sugerir e aplicar correções em programas antigos. Alguns podem não abrir.¦Serviços do Windows
+V¦PcaSvc¦4
+S¦M¦Software\Policies\Microsoft\Windows\AppCompat¦DisableEngine¦DWORD¦1
+S¦M¦Software\Policies\Microsoft\Windows\AppCompat¦AITEnable¦DWORD¦0
+S¦M¦Software\Policies\Microsoft\Windows\AppCompat¦DisablePCA¦DWORD¦1
+S¦M¦Software\Policies\Microsoft\Windows\AppCompat¦DisableUAR¦DWORD¦1
+S¦M¦Software\Policies\Microsoft\Windows\AppCompat¦DisableInventory¦DWORD¦1
+S¦M¦Software\Policies\Microsoft\Windows\AppCompat¦SbEnable¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\ScheduledDiagnostics¦EnabledExecution¦DWORD¦0
-V¦PcaSvc¦2
-D¦M¦Software\Policies\Microsoft\Windows\AppCompat¦DisableEngine
-D¦M¦Software\Policies\Microsoft\Windows\AppCompat¦AITEnable
-D¦M¦Software\Policies\Microsoft\Windows\AppCompat¦DisablePCA
-D¦M¦Software\Policies\Microsoft\Windows\AppCompat¦DisableUAR
-D¦M¦Software\Policies\Microsoft\Windows\AppCompat¦DisableInventory
-D¦M¦Software\Policies\Microsoft\Windows\AppCompat¦SbEnable
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\ScheduledDiagnostics¦EnabledExecution
#Search¦2¦2¦0¦¦Parar a indexação de arquivos¦Reduz o trabalho do disco. A busca continua, mas fica mais lenta e limitada.¦Serviços do Windows
+V¦WSearch¦4
-V¦WSearch¦2
#FaxService¦2¦0¦1¦¦Desligar o fax¦Para o serviço de fax. Quase ninguém usa.¦Serviços do Windows
+V¦Fax¦4
-V¦Fax¦3
#InsiderService¦2¦0¦1¦¦Sair das versões de teste¦O PC deixa de receber prévias do Programa Insider.¦Serviços do Windows
+V¦wisvc¦4
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\PreviewBuilds¦AllowBuildPreview¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\PreviewBuilds¦EnableConfigFlighting¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\PreviewBuilds¦EnableExperimentation¦DWORD¦0
+S¦M¦SOFTWARE\Microsoft\WindowsSelfHost\UI\Visibility¦HideInsiderPage¦DWORD¦1
-V¦wisvc¦3
-S¦M¦SOFTWARE\Policies\Microsoft\Windows\PreviewBuilds¦AllowBuildPreview¦DWORD¦1
-S¦M¦SOFTWARE\Policies\Microsoft\Windows\PreviewBuilds¦EnableConfigFlighting¦DWORD¦1
-S¦M¦SOFTWARE\Policies\Microsoft\Windows\PreviewBuilds¦EnableExperimentation¦DWORD¦1
-D¦M¦SOFTWARE\Microsoft\WindowsSelfHost\UI\Visibility¦HideInsiderPage
#Hibernation¦2¦1¦0¦¦Desligar a hibernação¦Libera vários GB no disco e desliga a inicialização rápida. Evite em notebook.¦Serviços do Windows
+C¦powercfg.exe¦/hibernate off¦
-C¦powercfg.exe¦/hibernate on¦
#StickyKeys¦2¦0¦0¦¦Shift sem interromper o jogo¦Apertar Shift várias vezes deixa de abrir o aviso das Teclas de Aderência.¦Aparência e digitação
+S¦U¦Control Panel\Accessibility\StickyKeys¦Flags¦SZ¦506
+S¦U¦Control Panel\Accessibility\Keyboard Response¦Flags¦SZ¦122
+S¦U¦Control Panel\Accessibility\ToggleKeys¦Flags¦SZ¦58
+S¦A¦.DEFAULT\Control Panel\Accessibility\StickyKeys¦Flags¦SZ¦506
+S¦A¦.DEFAULT\Control Panel\Accessibility\Keyboard Response¦Flags¦SZ¦122
+S¦A¦.DEFAULT\Control Panel\Accessibility\ToggleKeys¦Flags¦SZ¦58
-S¦U¦Control Panel\Accessibility\StickyKeys¦Flags¦SZ¦510
-S¦U¦Control Panel\Accessibility\Keyboard Response¦Flags¦SZ¦126
-S¦U¦Control Panel\Accessibility\ToggleKeys¦Flags¦SZ¦62
-S¦A¦.DEFAULT\Control Panel\Accessibility\StickyKeys¦Flags¦SZ¦510
-S¦A¦.DEFAULT\Control Panel\Accessibility\Keyboard Response¦Flags¦SZ¦126
-S¦A¦.DEFAULT\Control Panel\Accessibility\ToggleKeys¦Flags¦SZ¦62
#WindowsInk¦2¦1¦0¦¦Desligar o espaço da caneta¦Desliga o Windows Ink. Não use se você escreve ou desenha na tela.¦Serviços do Windows
+S¦M¦SOFTWARE\Policies\Microsoft\WindowsInkWorkspace¦AllowWindowsInkWorkspace¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\WindowsInkWorkspace¦AllowSuggestedAppsInWindowsInkWorkspace¦DWORD¦0
+S¦U¦SOFTWARE\Microsoft\TabletTip\1.7¦EnableInkingWithTouch¦DWORD¦0
-S¦M¦SOFTWARE\Policies\Microsoft\WindowsInkWorkspace¦AllowWindowsInkWorkspace¦DWORD¦1
-S¦M¦SOFTWARE\Policies\Microsoft\WindowsInkWorkspace¦AllowSuggestedAppsInWindowsInkWorkspace¦DWORD¦1
-S¦U¦SOFTWARE\Microsoft\TabletTip\1.7¦EnableInkingWithTouch¦DWORD¦1
#SpellingAndTypingFeatures¦2¦3¦0¦¦Digitar sem correção automática¦O Windows deixa de corrigir e sugerir palavras, principalmente no teclado virtual.¦Aparência e digitação
+S¦U¦SOFTWARE\Microsoft\TabletTip\1.7¦EnableAutocorrection¦DWORD¦0
+S¦U¦SOFTWARE\Microsoft\TabletTip\1.7¦EnableSpellchecking¦DWORD¦0
+S¦U¦Software\Microsoft\Input\Settings¦InsightsEnabled¦DWORD¦0
+S¦U¦SOFTWARE\Microsoft\TabletTip\1.7¦EnableDoubleTapSpace¦DWORD¦0
+S¦U¦SOFTWARE\Microsoft\TabletTip\1.7¦EnablePredictionSpaceInsertion¦DWORD¦0
+S¦U¦SOFTWARE\Microsoft\TabletTip\1.7¦EnableTextPrediction¦DWORD¦0
-S¦U¦SOFTWARE\Microsoft\TabletTip\1.7¦EnableAutocorrection¦DWORD¦1
-S¦U¦SOFTWARE\Microsoft\TabletTip\1.7¦EnableSpellchecking¦DWORD¦1
-S¦U¦Software\Microsoft\Input\Settings¦InsightsEnabled¦DWORD¦1
-S¦U¦SOFTWARE\Microsoft\TabletTip\1.7¦EnableDoubleTapSpace¦DWORD¦1
-S¦U¦SOFTWARE\Microsoft\TabletTip\1.7¦EnablePredictionSpaceInsertion¦DWORD¦1
-S¦U¦SOFTWARE\Microsoft\TabletTip\1.7¦EnableTextPrediction¦DWORD¦1
#CloudClipboard¦2¦1¦0¦¦Área de transferência simples¦Desliga o histórico do Win + V e a cópia entre aparelhos. Fica só o último item copiado.¦Serviços do Windows
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\System¦AllowClipboardHistory¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\System¦AllowCrossDeviceClipboard¦DWORD¦0
+S¦U¦Software\Microsoft\Clipboard¦EnableClipboardHistory¦DWORD¦0
+S¦M¦Software\Microsoft\Clipboard¦EnableClipboardHistory¦DWORD¦0
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\System¦AllowClipboardHistory
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\System¦AllowCrossDeviceClipboard
-D¦U¦Software\Microsoft\Clipboard¦EnableClipboardHistory
-D¦M¦Software\Microsoft\Clipboard¦EnableClipboardHistory
#QuickAccessHistory¦2¦1¦0¦E¦Explorador sem recentes¦Abre em Este Computador e esconde arquivos e pastas recentes. Também desliga o Histórico de Arquivos, que faz cópias de segurança.¦Explorador e botão direito
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer\OperationStatusManager¦EnthusiastMode¦DWORD¦1
+S¦U¦SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Advanced¦ShowSyncProviderNotifications¦DWORD¦0
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer¦ShowFrequent¦DWORD¦0
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer¦ShowRecent¦DWORD¦0
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced¦LaunchTo¦DWORD¦1
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Policies\Explorer¦HideSCAMeetNow¦DWORD¦1
+S¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer¦HideSCAMeetNow¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\FileHistory¦Disabled¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\File History¦Disabled¦DWORD¦1
+S¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\LogonUI\TestHooks¦DisablePreLaunch¦DWORD¦1
-S¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer\OperationStatusManager¦EnthusiastMode¦DWORD¦0
-S¦U¦SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Advanced¦ShowSyncProviderNotifications¦DWORD¦1
-S¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer¦ShowFrequent¦DWORD¦1
-S¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer¦ShowRecent¦DWORD¦1
-S¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced¦LaunchTo¦DWORD¦2
-D¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced¦ShowTaskViewButton
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\FileHistory¦Disabled
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\File History¦Disabled
-D¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer¦HideSCAMeetNow
-D¦U¦Software\Microsoft\Windows\CurrentVersion\Policies\Explorer¦HideSCAMeetNow
-D¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\LogonUI\TestHooks¦DisablePreLaunch
#MyPeople¦2¦0¦1¦E¦Barra sem contatos¦Recurso do Windows 10. Sem efeito no Windows 11.¦Barra de tarefas e Iniciar
+S¦U¦SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Advanced\People¦PeopleBand¦DWORD¦0
-S¦U¦SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Advanced\People¦PeopleBand¦DWORD¦1
#CastToDevice¦2¦3¦0¦E¦Tirar Transmitir para dispositivo¦Limpa essa opção do menu do botão direito.¦Explorador e botão direito
+S¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked¦{7AD84985-87B4-4a16-BE58-8B72A5B390F7}¦SZ¦Play to Menu
-D¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked¦{7AD84985-87B4-4a16-BE58-8B72A5B390F7}
#ErrorReporting¦2¦1¦0¦¦Não enviar relatórios de falha¦Quando um programa trava, nada é enviado para a Microsoft.¦Avisos e relatórios
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Error Reporting¦Disabled¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\PCHealth\ErrorReporting¦DoReport¦DWORD¦0
+S¦M¦SOFTWARE\Microsoft\Windows\Windows Error Reporting¦Disabled¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Error Reporting¦AutoApproveOSDumps¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Error Reporting¦LoggingDisabled¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Error Reporting¦DontSendAdditionalData¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Error Reporting¦DontShowUI¦DWORD¦1
+S¦M¦Software\Microsoft\Windows\Windows Error Reporting\Consent¦DefaultConsent¦DWORD¦0
+S¦M¦Software\Microsoft\Windows\Windows Error Reporting\Consent¦DefaultOverrideBehavior¦DWORD¦1
+V¦WerSvc¦4
+V¦wercplsupport¦4
+P¦if (-not (Get-NetFirewallRule -DisplayName 'Block-Windows-Error-Reporting' -ErrorAction SilentlyContinue)) { New-NetFirewallRule -DisplayName 'Block-Windows-Error-Reporting' -Direction Outbound -Action Block -Program '%SystemRoot%\system32\svchost.exe' -Service 'WerSvc' -Profile Any }
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Error Reporting¦Disabled
-D¦M¦SOFTWARE\Policies\Microsoft\PCHealth\ErrorReporting¦DoReport
-D¦M¦SOFTWARE\Microsoft\Windows\Windows Error Reporting¦Disabled
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Error Reporting¦AutoApproveOSDumps
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Error Reporting¦LoggingDisabled
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Error Reporting¦DontSendAdditionalData
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Error Reporting¦DontShowUI
-D¦M¦Software\Microsoft\Windows\Windows Error Reporting\Consent¦DefaultConsent
-D¦M¦Software\Microsoft\Windows\Windows Error Reporting\Consent¦DefaultOverrideBehavior
-V¦wercplsupport¦3
-V¦WerSvc¦2
-P¦Get-NetFirewallRule -DisplayName 'Block-Windows-Error-Reporting' -ErrorAction SilentlyContinue | Remove-NetFirewallRule
#GameBar¦2¦2¦0¦¦Desligar a Game Bar¦Desliga a barra e a gravação do Xbox. Também para o GameInput, usado por alguns controles e jogos.¦Serviços do Windows
+S¦M¦SOFTWARE\Microsoft\Windows\Dwm¦OverlayTestMode¦DWORD¦5
+S¦U¦Software\Microsoft\Windows\CurrentVersion\GameDVr¦AppCaptureEnabled¦DWORD¦0
+S¦U¦Software\Microsoft\Windows\CurrentVersion\GameDVr¦AudioCaptureEnabled¦DWORD¦0
+S¦U¦Software\Microsoft\Windows\CurrentVersion\GameDVr¦CursorCaptureEnabled¦DWORD¦0
+S¦U¦Software\Microsoft\GameBar¦UseNexusForGameBarEnabled¦DWORD¦0
+S¦U¦Software\Microsoft\GameBar¦ShowStartupPanel¦DWORD¦0
+S¦U¦System\GameConfigStore¦GameDVR_Enabled¦DWORD¦0
+S¦M¦Software\Policies\Microsoft\Windows\GameDVr¦AllowGameDVR¦DWORD¦0
+V¦GameInputSvc¦4
+T¦\Microsoft\Windows\GameInput\GameInput Service Start¦0
+T¦\Microsoft\Windows\GameInput\GameInput Rediscovery¦0
+T¦\Microsoft\Windows\GameDVR\StartDVR¦0
+S¦U¦Software\AMD\Cn¦EnableMetricsService¦DWORD¦0
-S¦U¦Software\Microsoft\Windows\CurrentVersion\GameDVr¦AppCaptureEnabled¦DWORD¦1
-S¦U¦Software\Microsoft\Windows\CurrentVersion\GameDVr¦AudioCaptureEnabled¦DWORD¦1
-S¦U¦Software\Microsoft\Windows\CurrentVersion\GameDVr¦CursorCaptureEnabled¦DWORD¦1
-S¦U¦Software\Microsoft\GameBar¦UseNexusForGameBarEnabled¦DWORD¦1
-S¦U¦Software\Microsoft\GameBar¦ShowStartupPanel¦DWORD¦1
-S¦U¦System\GameConfigStore¦GameDVR_Enabled¦DWORD¦1
-S¦M¦Software\Policies\Microsoft\Windows\GameDVr¦AllowGameDVR¦DWORD¦1
-V¦GameInputSvc¦3
-T¦\Microsoft\Windows\GameInput\GameInput Service Start¦1
-T¦\Microsoft\Windows\GameInput\GameInput Rediscovery¦1
-T¦\Microsoft\Windows\GameDVR\StartDVR¦1
-D¦U¦Software\AMD\Cn¦EnableMetricsService
-D¦M¦SOFTWARE\Microsoft\Windows\Dwm¦OverlayTestMode
#LockScreenNotifications¦2¦1¦0¦¦Tela de bloqueio sem avisos¦Ninguém lê suas notificações com o PC bloqueado.¦Avisos e relatórios
+S¦U¦Software\Policies\Microsoft\Windows\CurrentVersion\PushNotifications¦NoToastApplicationNotificationOnLockScreen¦DWORD¦1
-D¦U¦Software\Policies\Microsoft\Windows\CurrentVersion\PushNotifications¦NoToastApplicationNotificationOnLockScreen
#ToastNotifications¦2¦2¦0¦¦Nenhum aviso na tela¦Bloqueia os avisos de todos os programas, inclusive os importantes.¦Avisos e relatórios
+S¦U¦Software\Policies\Microsoft\Windows\CurrentVersion\PushNotifications¦NoToastApplicationNotification¦DWORD¦1
-D¦U¦Software\Policies\Microsoft\Windows\CurrentVersion\PushNotifications¦NoToastApplicationNotification
#NotificationCenter¦2¦2¦0¦E¦Tirar a central de avisos¦Remove o painel de notificações da barra. Reinicie o Explorador para ver a mudança.¦Avisos e relatórios
+S¦U¦Software\Policies\Microsoft\Windows\Explorer¦DisableNotificationCenter¦DWORD¦1
-D¦U¦Software\Policies\Microsoft\Windows\Explorer¦DisableNotificationCenter
#SuggestedActions¦2¦0¦1¦¦Copiar sem sugestões¦Copiar uma data ou um telefone deixa de abrir o menu de ações.¦Avisos e relatórios
+S¦U¦Software\Microsoft\Windows\CurrentVersion\SmartActionPlatform\SmartClipboard¦Disabled¦DWORD¦1
-D¦U¦Software\Microsoft\Windows\CurrentVersion\SmartActionPlatform\SmartClipboard¦Disabled
#ClassicContextMenu¦2¦3¦0¦E¦Botão direito completo¦Mostra todas as opções de uma vez, como no Windows 10.¦Explorador e botão direito
+S¦U¦Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32¦¦SZ¦
-X¦U¦Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}
#RecommendedSectionStartMenu¦2¦1¦0¦¦Iniciar sem recomendações¦Esconde a área Recomendado. Em algumas edições do Windows ela pode continuar aparecendo.¦Barra de tarefas e Iniciar
+S¦M¦SOFTWARE\Microsoft\PolicyManager\current\device\Start¦HideRecommendedSection¦DWORD¦1
+S¦M¦SOFTWARE\Microsoft\PolicyManager\current\device\Education¦IsEducationEnvironment¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\Explorer¦HideRecommendedSection¦DWORD¦1
-D¦M¦SOFTWARE\Microsoft\PolicyManager\current\device\Start¦HideRecommendedSection
-D¦M¦SOFTWARE\Microsoft\PolicyManager\current\device\Education¦IsEducationEnvironment
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\Explorer¦HideRecommendedSection
#TaskbarToLeft¦2¦3¦0¦E¦Ícones no canto esquerdo¦Leva o Iniciar e os ícones da barra para a esquerda.¦Barra de tarefas e Iniciar
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced¦TaskbarAl¦DWORD¦0
-S¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced¦TaskbarAl¦DWORD¦1
#SnapAssist¦2¦3¦0¦E¦Janelas sem encaixe automático¦Arrastar uma janela até a borda deixa de dividir a tela.¦Barra de tarefas e Iniciar
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced¦EnableSnapAssistFlyout¦DWORD¦0
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced¦EnableSnapBar¦DWORD¦0
+S¦U¦Control Panel\Desktop¦DockMoving¦SZ¦0
-S¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced¦EnableSnapAssistFlyout¦DWORD¦1
-S¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced¦EnableSnapBar¦DWORD¦1
-S¦U¦Control Panel\Desktop¦DockMoving¦SZ¦1
#Widgets¦2¦0¦1¦E¦Barra sem widgets¦Remove o painel de clima e notícias do Windows 11.¦Barra de tarefas e Iniciar
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced¦TaskbarDa¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Feeds¦EnableFeeds¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Dsh¦AllowNewsAndInterests¦DWORD¦0
-D¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced¦TaskbarDa
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Feeds¦EnableFeeds
-D¦M¦SOFTWARE\Policies\Microsoft\Dsh¦AllowNewsAndInterests
#Chat¦2¦0¦1¦E¦Barra sem o Chat do Teams¦Esconde o ícone do Chat no Windows 11.¦Barra de tarefas e Iniciar
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced¦TaskbarMn¦DWORD¦0
-D¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced¦TaskbarMn
#FilesCompactMode¦2¦3¦0¦E¦Lista de arquivos compacta¦Diminui o espaço entre os itens para caber mais na tela.¦Explorador e botão direito
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced¦UseCompactMode¦DWORD¦1
-S¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced¦UseCompactMode¦DWORD¦0
#EndTask¦2¦0¦1¦E¦Fechar travados pela barra¦Acrescenta Finalizar tarefa ao botão direito dos ícones da barra.¦Barra de tarefas e Iniciar
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\TaskbarDeveloperSettings¦TaskbarEndTask¦DWORD¦1
-S¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\TaskbarDeveloperSettings¦TaskbarEndTask¦DWORD¦0
#Stickers¦2¦3¦0¦¦Área de trabalho sem adesivos¦Desliga os adesivos sobre o papel de parede do Windows 11.¦Aparência e digitação
+D¦M¦SOFTWARE\Microsoft\PolicyManager\current\device\Stickers¦EnableStickers
-S¦M¦SOFTWARE\Microsoft\PolicyManager\current\device\Stickers¦EnableStickers¦DWORD¦1
#CoPilotAI¦2¦2¦0¦E¦Remover o Copilot¦Bloqueia e desinstala o assistente. Para ter de volta, pode ser preciso reinstalar pela Store.¦Inteligência artificial
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot¦TurnOffWindowsCopilot¦DWORD¦1
+S¦U¦Software\Policies\Microsoft\Windows\WindowsCopilot¦TurnOffWindowsCopilot¦DWORD¦1
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced¦ShowCopilotButton¦DWORD¦0
+S¦U¦Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked¦{64134153-2E11-492F-8181-314091BA79A3}¦SZ¦Copilot
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\Appx\RemoveDefaultMicrosoftStorePackages¦Enabled¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\Appx\RemoveDefaultMicrosoftStorePackages\Microsoft.Copilot_8wekyb3d8bbwe¦RemovedPackage¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\Appx\RemoveDefaultMicrosoftStorePackages\Microsoft.Windows.Ai.Fabric_8wekyb3d8bbwe¦RemovedPackage¦DWORD¦1
+V¦WSAIFabricSvc¦4
+P¦foreach ($t in @('Microsoft.Windows.Copilot','MicrosoftWindows.Client.Copilot','Microsoft.Windows.Ai.Copilot.Provider','Microsoft.Copilot')) { $w='*'+$t+'*'; Get-AppxPackage -AllUsers -Name $w | Remove-AppxPackage -AllUsers -ErrorAction SilentlyContinue; Get-AppxProvisionedPackage -Online | Where-Object { $_.DisplayName -like $w } | Remove-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue | Out-Null }
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot¦TurnOffWindowsCopilot
-D¦U¦Software\Policies\Microsoft\Windows\WindowsCopilot¦TurnOffWindowsCopilot
-D¦U¦Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked¦{64134153-2E11-492F-8181-314091BA79A3}
-S¦U¦Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced¦ShowCopilotButton¦DWORD¦1
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\Appx\RemoveDefaultMicrosoftStorePackages\Microsoft.Copilot_8wekyb3d8bbwe¦RemovedPackage
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\Appx\RemoveDefaultMicrosoftStorePackages\Microsoft.Windows.Ai.Fabric_8wekyb3d8bbwe¦RemovedPackage
-P¦Get-AppxPackage -AllUsers *Copilot* | ForEach-Object { Add-AppxPackage -Register ""$($_.InstallLocation)\\appxmanifest.xml"" -DisableDevelopmentMode }
#WindowsRecall¦2¦2¦0¦¦Bloquear o Recall¦Impede o Windows de guardar imagens do que aparece na sua tela.¦Inteligência artificial
+T¦\Microsoft\Windows\WindowsAI\Recall\InitialConfiguration¦0
+T¦\Microsoft\Windows\WindowsAI\Recall\PolicyConfiguration¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsAI¦DisableAIDataAnalysis¦DWORD¦1
+S¦U¦Software\Policies\Microsoft\Windows\WindowsAI¦DisableAIDataAnalysis¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsAI¦TurnOffSavingSnapshots¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsAI¦AllowRecallEnablement¦DWORD¦0
+V¦WSAIFabricSvc¦4
+C¦dism.exe¦/Online /Disable-Feature /FeatureName:Recall /Remove /NoRestart /Quiet¦
+P¦Get-AppxPackage -AllUsers *AiFabric* | Remove-AppxPackage -AllUsers
+P¦Get-AppxPackage -AllUsers *WindowsIntelligence* | Remove-AppxPackage -AllUsers
-T¦\Microsoft\Windows\WindowsAI\Recall\InitialConfiguration¦1
-T¦\Microsoft\Windows\WindowsAI\Recall\PolicyConfiguration¦1
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsAI¦DisableAIDataAnalysis
-D¦U¦Software\Policies\Microsoft\Windows\WindowsAI¦DisableAIDataAnalysis
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsAI¦TurnOffSavingSnapshots
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsAI¦AllowRecallEnablement
-V¦WSAIFabricSvc¦3
-C¦dism.exe¦/Online /Enable-Feature /FeatureName:Recall /NoRestart¦
-P¦Get-AppxPackage -AllUsers *AiFabric* | ForEach-Object { Add-AppxPackage -Register ""$($_.InstallLocation)\appxmanifest.xml"" -DisableDevelopmentMode }
#WindowsAI¦2¦2¦0¦E¦Windows sem IA¦Desliga os recursos de IA do sistema, do Paint, do Bloco de Notas e do Edge. Nenhum arquivo é apagado.¦Inteligência artificial
+S¦U¦Software\Microsoft\Windows\CurrentVersion\GameBar¦UseGamingCopilot¦DWORD¦0
+S¦U¦Software\Microsoft\Windows\CurrentVersion\GameDVR¦AppCaptureEnabled¦DWORD¦0
+S¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\Control Panel\Glass¦IsEyeContactEnabled¦DWORD¦0
+S¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\Control Panel\Glass¦IsVoiceFocusEnabled¦DWORD¦0
+S¦U¦Software\Microsoft\Speech_OneCore\Settings\VoiceActivation\AppLaunchAllowed¦AgentAllowed¦DWORD¦0
+S¦U¦Software\Microsoft\Notepad¦ShowRewriteButton¦DWORD¦0
+S¦M¦SOFTWARE\Policies\WindowsNotepad¦DisableAIFeatures¦DWORD¦1
+S¦U¦Software\Microsoft\OneDrive¦EnablePeopleProcessing¦DWORD¦0
+S¦U¦Software\Policies\Microsoft\Windows\Paint¦AllowCocreator¦DWORD¦0
+S¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint¦DisableImageCreator¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Intelligence¦AllowWindowsIntelligence¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Edge¦ComposeEnabled¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Edge¦HubsSidebarEnabled¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Edge¦GenAILocalFoundationalModelSettings¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Search¦EnableDynamicContentInSearchBox¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsAI¦DisableAgentConnectors¦DWORD¦1
+P¦$p='HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer'; $n='SettingsPageVisibility'; $v=(Get-ItemProperty $p $n -EA 0).$n; if($v -notlike '*hide:aicomponents*'){$nv=$v+';hide:aicomponents;appactions'; Set-ItemProperty $p $n $nv -Force}
+V¦AiFabric¦4
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsAI¦DisableAIDataCollection¦DWORD¦1
+V¦InputInsights¦4
+T¦\Microsoft\Windows\Input\InputInsights¦0
+T¦\Microsoft\Windows\WindowsAI\AIHost¦0
+T¦\Microsoft\Windows\WindowsAI\AIFeedback¦0
-D¦U¦Software\Microsoft\Windows\CurrentVersion\GameBar¦UseGamingCopilot
-S¦U¦Software\Microsoft\Windows\CurrentVersion\GameDVR¦AppCaptureEnabled¦DWORD¦1
-D¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\Control Panel\Glass¦IsEyeContactEnabled
-D¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\Control Panel\Glass¦IsVoiceFocusEnabled
-S¦U¦Software\Microsoft\Speech_OneCore\Settings\VoiceActivation\AppLaunchAllowed¦AgentAllowed¦DWORD¦1
-D¦U¦Software\Microsoft\Notepad¦ShowRewriteButton
-D¦M¦SOFTWARE\Policies\WindowsNotepad¦DisableAIFeatures
-S¦U¦Software\Microsoft\OneDrive¦EnablePeopleProcessing¦DWORD¦1
-D¦U¦Software\Policies\Microsoft\Windows\Paint¦AllowCocreator
-D¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint¦DisableImageCreator
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Intelligence¦AllowWindowsIntelligence
-D¦M¦SOFTWARE\Policies\Microsoft\Edge¦ComposeEnabled
-D¦M¦SOFTWARE\Policies\Microsoft\Edge¦HubsSidebarEnabled
-D¦M¦SOFTWARE\Policies\Microsoft\Edge¦GenAILocalFoundationalModelSettings
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\Windows Search¦EnableDynamicContentInSearchBox
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsAI¦DisableAgentConnectors
-P¦$p='HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer'; $n='SettingsPageVisibility'; $v=(Get-ItemProperty $p $n -EA 0).$n; if($v){$nv=$v -replace ';hide:aicomponents;appactions',''; Set-ItemProperty $p $n $nv -Force}
-V¦AiFabric¦3
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsAI¦DisableAIDataCollection
-V¦InputInsights¦3
-T¦\Microsoft\Windows\Input\InputInsights¦1
-T¦\Microsoft\Windows\WindowsAI\AIHost¦1
-T¦\Microsoft\Windows\WindowsAI\AIFeedback¦1
-P¦Get-AppxPackage -AllUsers *AIX* | ForEach-Object { Add-AppxPackage -Register ""$($_.InstallLocation)\appxmanifest.xml"" -DisableDevelopmentMode }
#EdgeDiscoverBar¦2¦0¦1¦¦Edge sem barra lateral¦Esconde a barra e o botão Descobrir do navegador.¦Inteligência artificial
+S¦M¦SOFTWARE\Policies\Microsoft\Edge¦HubsSidebarEnabled¦DWORD¦0
+S¦U¦SOFTWARE\Policies\Microsoft\Edge¦HubsSidebarEnabled¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Edge¦WebWidgetAllowed¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Edge¦StandaloneHubsSidebarEnabled¦DWORD¦0
-D¦M¦SOFTWARE\Policies\Microsoft\Edge¦HubsSidebarEnabled
-D¦U¦SOFTWARE\Policies\Microsoft\Edge¦HubsSidebarEnabled
-D¦M¦SOFTWARE\Policies\Microsoft\Edge¦WebWidgetAllowed
-D¦M¦SOFTWARE\Policies\Microsoft\Edge¦StandaloneHubsSidebarEnabled
#VBS¦2¦2¦0¦R¦Desligar o isolamento por virtualização¦Pode dar mais FPS, mas enfraquece a proteção do Windows (VBS). Os anti-cheats do Valorant e da FACEIT podem exigir ligado. Exige reinício.¦Serviços do Windows
+S¦M¦SYSTEM\CurrentControlSet\Control\DeviceGuard¦EnableVirtualizationBasedSecurity¦DWORD¦0
+S¦M¦SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity¦Enabled¦DWORD¦0
+S¦M¦SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\KernelShadowStacks¦Enabled¦DWORD¦0
+S¦M¦SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\CredentialGuard¦Enabled¦DWORD¦0
+S¦M¦SYSTEM\CurrentControlSet\Control\Lsa¦RunAsPPL¦DWORD¦0
+C¦bcdedit.exe¦/set hypervisorlaunchtype off¦
-S¦M¦SYSTEM\CurrentControlSet\Control\DeviceGuard¦EnableVirtualizationBasedSecurity¦DWORD¦1
-S¦M¦SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity¦Enabled¦DWORD¦1
-S¦M¦SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\KernelShadowStacks¦Enabled¦DWORD¦1
-S¦M¦SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\CredentialGuard¦Enabled¦DWORD¦1
-S¦M¦SYSTEM\CurrentControlSet\Control\Lsa¦RunAsPPL¦DWORD¦1
-C¦bcdedit.exe¦/set hypervisorlaunchtype auto¦
#TakeOwnership¦2¦3¦0¦E¦Assumir a posse de arquivos¦Acrescenta ao botão direito uma opção para liberar arquivos sem permissão. Não use em pastas do Windows.¦Explorador e botão direito
+S¦C¦*\shell\runas¦¦SZ¦Take Ownership
+S¦C¦*\shell\runas¦NoWorkingDirectory¦SZ¦
+S¦C¦*\shell\runas¦HasLUAShield¦SZ¦
+S¦C¦*\shell\runas\command¦¦SZ¦cmd.exe /c takeown /f ""%1"" && icacls ""%1"" /grant administrators:F
+S¦C¦*\shell\runas\command¦IsolatedCommand¦SZ¦cmd.exe /c takeown /f ""%1"" && icacls ""%1"" /grant administrators:F
+S¦C¦Directory\shell\runas¦¦SZ¦Take Ownership
+S¦C¦Directory\shell\runas¦NoWorkingDirectory¦SZ¦
+S¦C¦Directory\shell\runas¦HasLUAShield¦SZ¦
+S¦C¦Directory\shell\runas\command¦¦SZ¦cmd.exe /c takeown /f ""%1"" /r /d y && icacls ""%1"" /grant administrators:F /t
+S¦C¦Directory\shell\runas\command¦IsolatedCommand¦SZ¦cmd.exe /c takeown /f ""%1"" /r /d y && icacls ""%1"" /grant administrators:F /t
-X¦C¦*\shell\runas
-X¦C¦Directory\shell\runas
#OpenCmdHere¦2¦3¦0¦E¦Abrir o terminal na pasta¦Clique com o botão direito no fundo da pasta para abrir o Prompt ali.¦Explorador e botão direito
+S¦C¦Directory\Background\shell\OpenCmdHere¦¦SZ¦Open Command Prompt Here
+S¦C¦Directory\Background\shell\OpenCmdHere¦Icon¦SZ¦cmd.exe
+S¦C¦Directory\Background\shell\OpenCmdHere\command¦¦SZ¦cmd.exe /s /k pushd ""%V""
-X¦C¦Directory\Background\shell\OpenCmdHere
#CopyFilePath¦2¦3¦0¦E¦Copiar o caminho do arquivo¦Acrescenta ao botão direito uma opção que copia o endereço completo.¦Explorador e botão direito
+S¦C¦*\shell\CopyFilePath¦¦SZ¦Copy File Path
+S¦C¦*\shell\CopyFilePath¦Icon¦SZ¦shell32.dll,134
+S¦C¦*\shell\CopyFilePath\command¦¦SZ¦cmd.exe /c echo ""%1"" | clip
-X¦C¦*\shell\CopyFilePath
#NetworkThrottling¦3¦0¦1¦R¦Rede livre durante áudio e vídeo¦Tira o limite de pacotes que o Windows aplica enquanto toca som ou vídeo.¦Resposta da conexão
+S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile¦NetworkThrottlingIndex¦DWORD¦4294967295
-S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile¦NetworkThrottlingIndex¦DWORD¦10
#Nagle¦3¦1¦0¦R¦Enviar pacotes na hora¦O Windows não espera juntar dados antes de enviar (Nagle). Só ajuda em jogos que usam TCP. Os que usam UDP não mudam.¦Resposta da conexão
+S¦M¦SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\[*]¦TcpAckFrequency¦DWORD¦1
+S¦M¦SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\[*]¦TCPNoDelay¦DWORD¦1
-D¦M¦SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\[*]¦TcpAckFrequency
-D¦M¦SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\[*]¦TCPNoDelay
#RSS¦3¦0¦1¦¦Dividir a rede entre os núcleos¦Vários núcleos cuidam do que chega pela rede (RSS). Ajuda em internet rápida.¦Resposta da conexão
+C¦netsh.exe¦int tcp set global rss=enabled¦
-C¦netsh.exe¦int tcp set global rss=enabled¦
#ECN¦3¦1¦0¦¦Aviso de congestionamento¦O roteador pode pedir calma sem descartar pacotes (ECN). Alguns roteadores antigos não aceitam.¦Resposta da conexão
+C¦netsh.exe¦int tcp set global ecncapability=enabled¦
-C¦netsh.exe¦int tcp set global ecncapability=disabled¦
#Congestion¦3¦2¦0¦¦Controle de envio CTCP¦Troca o método que regula a velocidade de envio. O padrão atual do Windows costuma ser melhor, então compare antes de manter.¦Resposta da conexão
+C¦netsh.exe¦int tcp set supplemental template=internet congestionprovider=ctcp¦
+C¦netsh.exe¦int tcp set supplemental template=internetcustom congestionprovider=ctcp¦
-C¦netsh.exe¦int tcp set supplemental template=internet congestionprovider=default¦
-C¦netsh.exe¦int tcp set supplemental template=internetcustom congestionprovider=default¦
#IPv6¦3¦2¦0¦R¦Usar só IPv4¦Desliga o IPv6. Pode causar falhas em redes e serviços que dependem dele.¦Protocolos e compartilhamento
+S¦M¦SYSTEM\CurrentControlSet\Services\Tcpip6\Parameters¦DisabledComponents¦DWORD¦255
-S¦M¦SYSTEM\CurrentControlSet\Services\Tcpip6\Parameters¦DisabledComponents¦DWORD¦0
#P2PDelivery¦3¦0¦1¦¦Não repassar atualizações¦Sua internet deixa de ser usada para enviar atualizações do Windows a outros PCs.¦Protocolos e compartilhamento
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization¦DODownloadMode¦DWORD¦0
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization¦DODownloadMode
#Hotspot20¦3¦1¦0¦¦Não entrar em hotspots de operadora¦Desliga a conexão automática do Hotspot 2.0.¦Protocolos e compartilhamento
+S¦M¦SOFTWARE\Microsoft\WlanSvc\AnqpCache¦OsuRegistrationStatus¦DWORD¦0
+S¦M¦SOFTWARE\Microsoft\WcmSvc\wifinetworkmanager\config¦AutoConnectAllowedOEM¦DWORD¦0
-D¦M¦SOFTWARE\Microsoft\WlanSvc\AnqpCache¦OsuRegistrationStatus
-D¦M¦SOFTWARE\Microsoft\WcmSvc\wifinetworkmanager\config¦AutoConnectAllowedOEM
#NetBIOS¦3¦2¦0¦R¦Fechar o NetBIOS¦Desliga um jeito antigo de achar PCs na rede. Aparelhos muito velhos podem sumir da lista.¦Protocolos e compartilhamento
+S¦M¦SYSTEM\CurrentControlSet\Services\NetBT\Parameters\Interfaces\[*]¦NetbiosOptions¦DWORD¦2
-S¦M¦SYSTEM\CurrentControlSet\Services\NetBT\Parameters\Interfaces\[*]¦NetbiosOptions¦DWORD¦0
#WU_Security¦0¦1¦0¦¦Só correções de segurança¦Adia as novas versões do Windows por 365 dias e continua recebendo a proteção.¦Windows Update, escolha só um
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU¦AUOptions¦DWORD¦3
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU¦NoAutoUpdate¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU¦NoAutoRebootWithLoggedOnUsers¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DeferFeatureUpdates¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DeferFeatureUpdatesPeriodInDays¦DWORD¦365
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DeferQualityUpdates¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DeferQualityUpdatesPeriodInDays¦DWORD¦0
+D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DoNotConnectToWindowsUpdateInternetLocations
+V¦wuauserv¦3
+V¦UsoSvc¦3
+V¦BITS¦3
+V¦DoSvc¦3
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DoNotConnectToWindowsUpdateInternetLocations
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DisableWindowsUpdateAccess
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU¦AUOptions
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU¦NoAutoUpdate
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU¦NoAutoRebootWithLoggedOnUsers
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DeferFeatureUpdates
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DeferFeatureUpdatesPeriodInDays
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DeferQualityUpdates
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DeferQualityUpdatesPeriodInDays
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦AllowOptionalContent
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦SetAllowOptionalContent
-D¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\DeliveryOptimization\Config¦DODownloadMode
-D¦M¦SOFTWARE\Policies\Microsoft\Speech¦AllowSpeechModelUpdate
-D¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Schedule\Maintenance¦MaintenanceDisabled
-D¦M¦SOFTWARE\Microsoft\WindowsUpdate\UX\Settings¦AllowMUUpdateService
-D¦M¦SOFTWARE\Microsoft\WindowsUpdate\UX\Settings¦RestartNotificationsAllowed2
-D¦M¦SOFTWARE\Microsoft\WindowsUpdate\UX\Settings¦AllowOptionalContent
-D¦M¦SOFTWARE\Microsoft\WindowsUpdate\UX\Settings¦DeferFeatureUpdatesPeriodInDays
-D¦M¦SOFTWARE\Microsoft\WindowsUpdate\UX\Settings¦DeferQualityUpdatesPeriodInDays
-D¦M¦SOFTWARE\Microsoft\WindowsUpdate\UX\Settings¦IsContinuousInnovationOptedIn
-D¦M¦SOFTWARE\Microsoft\WindowsUpdate\UX\Settings¦IsExpedited
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦SetPolicyDrivenUpdateSourceForDriverUpdates
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦SetPolicyDrivenUpdateSourceForFeatureUpdates
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦SetPolicyDrivenUpdateSourceForQualityUpdates
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦SetPolicyDrivenUpdateSourceForOtherUpdates
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦ManagePreviewBuildsPolicyValue
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦BranchReadinessLevel
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦PauseFeatureUpdatesStartTime
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦PauseQualityUpdatesStartTime
-V¦DoSvc¦2
-V¦wuauserv¦3
-V¦UsoSvc¦3
-V¦BITS¦2
-V¦WaaSMedicSvc¦3
-P¦Get-ScheduledTask -TaskPath '\Microsoft\Windows\UpdateOrchestrator\*' -ErrorAction SilentlyContinue | Enable-ScheduledTask -ErrorAction SilentlyContinue
-P¦Get-ScheduledTask -TaskPath '\Microsoft\Windows\WindowsUpdate\*' -ErrorAction SilentlyContinue | Enable-ScheduledTask -ErrorAction SilentlyContinue
#WU_Manually¦0¦1¦0¦¦Perguntar antes de baixar¦O Windows avisa e você decide quando baixar e instalar.¦Windows Update, escolha só um
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU¦AUOptions¦DWORD¦2
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU¦NoAutoUpdate¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU¦NoAutoRebootWithLoggedOnUsers¦DWORD¦1
+D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DeferFeatureUpdates
+D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DeferFeatureUpdatesPeriodInDays
+D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DeferQualityUpdates
+D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DeferQualityUpdatesPeriodInDays
+D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DoNotConnectToWindowsUpdateInternetLocations
+V¦wuauserv¦3
+V¦UsoSvc¦3
+V¦BITS¦3
+V¦DoSvc¦3
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DoNotConnectToWindowsUpdateInternetLocations
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DisableWindowsUpdateAccess
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU¦AUOptions
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU¦NoAutoUpdate
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU¦NoAutoRebootWithLoggedOnUsers
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DeferFeatureUpdates
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DeferFeatureUpdatesPeriodInDays
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DeferQualityUpdates
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DeferQualityUpdatesPeriodInDays
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦AllowOptionalContent
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦SetAllowOptionalContent
-D¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\DeliveryOptimization\Config¦DODownloadMode
-D¦M¦SOFTWARE\Policies\Microsoft\Speech¦AllowSpeechModelUpdate
-D¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Schedule\Maintenance¦MaintenanceDisabled
-D¦M¦SOFTWARE\Microsoft\WindowsUpdate\UX\Settings¦AllowMUUpdateService
-D¦M¦SOFTWARE\Microsoft\WindowsUpdate\UX\Settings¦RestartNotificationsAllowed2
-D¦M¦SOFTWARE\Microsoft\WindowsUpdate\UX\Settings¦AllowOptionalContent
-D¦M¦SOFTWARE\Microsoft\WindowsUpdate\UX\Settings¦DeferFeatureUpdatesPeriodInDays
-D¦M¦SOFTWARE\Microsoft\WindowsUpdate\UX\Settings¦DeferQualityUpdatesPeriodInDays
-D¦M¦SOFTWARE\Microsoft\WindowsUpdate\UX\Settings¦IsContinuousInnovationOptedIn
-D¦M¦SOFTWARE\Microsoft\WindowsUpdate\UX\Settings¦IsExpedited
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦SetPolicyDrivenUpdateSourceForDriverUpdates
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦SetPolicyDrivenUpdateSourceForFeatureUpdates
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦SetPolicyDrivenUpdateSourceForQualityUpdates
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦SetPolicyDrivenUpdateSourceForOtherUpdates
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦ManagePreviewBuildsPolicyValue
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦BranchReadinessLevel
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦PauseFeatureUpdatesStartTime
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦PauseQualityUpdatesStartTime
-V¦DoSvc¦2
-V¦wuauserv¦3
-V¦UsoSvc¦3
-V¦BITS¦2
-V¦WaaSMedicSvc¦3
-P¦Get-ScheduledTask -TaskPath '\Microsoft\Windows\UpdateOrchestrator\*' -ErrorAction SilentlyContinue | Enable-ScheduledTask -ErrorAction SilentlyContinue
-P¦Get-ScheduledTask -TaskPath '\Microsoft\Windows\WindowsUpdate\*' -ErrorAction SilentlyContinue | Enable-ScheduledTask -ErrorAction SilentlyContinue
#WU_Disabled¦0¦2¦0¦¦Atualizações desligadas¦O PC fica sem correções de segurança. Use só por pouco tempo.¦Windows Update, escolha só um
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU¦NoAutoUpdate¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DoNotConnectToWindowsUpdateInternetLocations¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU¦AUOptions¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU¦NoAutoRebootWithLoggedOnUsers¦DWORD¦1
+S¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DisableWindowsUpdateAccess¦DWORD¦1
+S¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\DeliveryOptimization\Config¦DODownloadMode¦DWORD¦0
+S¦M¦SOFTWARE\Policies\Microsoft\Speech¦AllowSpeechModelUpdate¦DWORD¦0
+S¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Schedule\Maintenance¦MaintenanceDisabled¦DWORD¦1
+V¦wuauserv¦4
+V¦UsoSvc¦4
+V¦BITS¦4
+V¦DoSvc¦3
+P¦Get-ScheduledTask -TaskPath '\Microsoft\Windows\UpdateOrchestrator\*' -ErrorAction SilentlyContinue | Disable-ScheduledTask -ErrorAction SilentlyContinue
+P¦Get-ScheduledTask -TaskPath '\Microsoft\Windows\WindowsUpdate\*' -ErrorAction SilentlyContinue | Disable-ScheduledTask -ErrorAction SilentlyContinue
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DoNotConnectToWindowsUpdateInternetLocations
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DisableWindowsUpdateAccess
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU¦AUOptions
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU¦NoAutoUpdate
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU¦NoAutoRebootWithLoggedOnUsers
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DeferFeatureUpdates
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DeferFeatureUpdatesPeriodInDays
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DeferQualityUpdates
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DeferQualityUpdatesPeriodInDays
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦AllowOptionalContent
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦SetAllowOptionalContent
-D¦M¦SOFTWARE\Microsoft\Windows\CurrentVersion\DeliveryOptimization\Config¦DODownloadMode
-D¦M¦SOFTWARE\Policies\Microsoft\Speech¦AllowSpeechModelUpdate
-D¦M¦SOFTWARE\Microsoft\Windows NT\CurrentVersion\Schedule\Maintenance¦MaintenanceDisabled
-D¦M¦SOFTWARE\Microsoft\WindowsUpdate\UX\Settings¦AllowMUUpdateService
-D¦M¦SOFTWARE\Microsoft\WindowsUpdate\UX\Settings¦RestartNotificationsAllowed2
-D¦M¦SOFTWARE\Microsoft\WindowsUpdate\UX\Settings¦AllowOptionalContent
-D¦M¦SOFTWARE\Microsoft\WindowsUpdate\UX\Settings¦DeferFeatureUpdatesPeriodInDays
-D¦M¦SOFTWARE\Microsoft\WindowsUpdate\UX\Settings¦DeferQualityUpdatesPeriodInDays
-D¦M¦SOFTWARE\Microsoft\WindowsUpdate\UX\Settings¦IsContinuousInnovationOptedIn
-D¦M¦SOFTWARE\Microsoft\WindowsUpdate\UX\Settings¦IsExpedited
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦SetPolicyDrivenUpdateSourceForDriverUpdates
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦SetPolicyDrivenUpdateSourceForFeatureUpdates
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦SetPolicyDrivenUpdateSourceForQualityUpdates
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦SetPolicyDrivenUpdateSourceForOtherUpdates
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦ManagePreviewBuildsPolicyValue
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦BranchReadinessLevel
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦PauseFeatureUpdatesStartTime
-D¦M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦PauseQualityUpdatesStartTime
-V¦DoSvc¦2
-V¦wuauserv¦3
-V¦UsoSvc¦3
-V¦BITS¦2
-V¦WaaSMedicSvc¦3
-P¦Get-ScheduledTask -TaskPath '\Microsoft\Windows\UpdateOrchestrator\*' -ErrorAction SilentlyContinue | Enable-ScheduledTask -ErrorAction SilentlyContinue
-P¦Get-ScheduledTask -TaskPath '\Microsoft\Windows\WindowsUpdate\*' -ErrorAction SilentlyContinue | Enable-ScheduledTask -ErrorAction SilentlyContinue";
 public const string Policies=@"M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU¦NoAutoUpdate¦Windows Update¦Atualizações automáticas desligadas
M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU¦AUOptions¦Windows Update¦Modo das atualizações automáticas
M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU¦NoAutoRebootWithLoggedOnUsers¦Windows Update¦Reinício com alguém usando o PC
M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DoNotConnectToWindowsUpdateInternetLocations¦Windows Update¦Acesso aos servidores de atualização
M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦ExcludeWUDriversInQualityUpdate¦Windows Update¦Drivers fora do Windows Update
M¦SOFTWARE\Policies\Microsoft\Windows\DataCollection¦AllowTelemetry¦Coleta de dados¦Nível de diagnóstico do Windows
M¦SOFTWARE\Policies\Microsoft\Windows\DataCollection¦DoNotShowFeedbackNotifications¦Coleta de dados¦Pedidos de opinião
M¦SOFTWARE\Policies\Microsoft\Windows\AdvertisingInfo¦DisabledByGroupPolicy¦Coleta de dados¦Identificador de anúncios
M¦SOFTWARE\Policies\Microsoft\SQMClient\Windows¦CEIPEnable¦Coleta de dados¦Programa de melhoria da Microsoft
M¦SOFTWARE\Policies\Microsoft\Windows\System¦PublishUserActivities¦Coleta de dados¦Registro das suas atividades
M¦SOFTWARE\Policies\Microsoft\Windows\System¦UploadUserActivities¦Coleta de dados¦Envio das suas atividades
M¦SOFTWARE\Policies\Microsoft\Windows\Windows Search¦AllowCortana¦Pesquisa¦Cortana
M¦SOFTWARE\Policies\Microsoft\Windows\Windows Search¦DisableWebSearch¦Pesquisa¦Busca na internet pelo Iniciar
M¦SOFTWARE\Policies\Microsoft\Windows\Windows Search¦ConnectedSearchUseWeb¦Pesquisa¦Resultados online na busca
M¦SOFTWARE\Policies\Microsoft\Windows\Windows Search¦AllowCloudSearch¦Pesquisa¦Busca em arquivos da nuvem
M¦SOFTWARE\Policies\Microsoft\WindowsStore¦AutoDownload¦Microsoft Store¦Atualização automática dos aplicativos
M¦SOFTWARE\Policies\Microsoft\Windows\CloudContent¦DisableWindowsConsumerFeatures¦Microsoft Store¦Aplicativos e ofertas sugeridos
M¦SOFTWARE\Policies\Microsoft\Windows\CloudContent¦DisableSoftLanding¦Microsoft Store¦Dicas do Windows
M¦SOFTWARE\Policies\Microsoft\Windows\CloudContent¦DisableCloudOptimizedContent¦Microsoft Store¦Conteúdo promocional da nuvem
M¦SOFTWARE\Policies\Microsoft\Windows\OneDrive¦DisableFileSyncNGSC¦OneDrive¦Sincronização do OneDrive
M¦SOFTWARE\Policies\Microsoft\Windows\System¦EnableSmartScreen¦Segurança¦SmartScreen
M¦SOFTWARE\Policies\Microsoft\Windows\Windows Error Reporting¦Disabled¦Relatórios de erro¦Relatórios de falha
M¦SOFTWARE\Policies\Microsoft\PCHealth\ErrorReporting¦DoReport¦Relatórios de erro¦Relatórios de falha, chave antiga
M¦SOFTWARE\Policies\Microsoft\Windows NT\SystemRestore¦DisableSR¦Restauração do Sistema¦Restauração do Sistema
M¦SOFTWARE\Policies\Microsoft\Windows NT\SystemRestore¦DisableConfig¦Restauração do Sistema¦Tela de configuração da restauração
M¦SOFTWARE\Policies\Microsoft\Windows\PreviewBuilds¦AllowBuildPreview¦Programa Insider¦Versões de teste do Windows
M¦SOFTWARE\Policies\Microsoft\Windows\PreviewBuilds¦EnableConfigFlighting¦Programa Insider¦Configurações experimentais
M¦SOFTWARE\Policies\Microsoft\Windows\PreviewBuilds¦EnableExperimentation¦Programa Insider¦Experimentos da Microsoft
M¦SOFTWARE\Policies\Microsoft\InputPersonalization¦AllowInputPersonalization¦Digitação e voz¦Aprendizado com a sua escrita
M¦SOFTWARE\Policies\Microsoft\Windows\TabletPC¦PreventHandwritingDataSharing¦Digitação e voz¦Envio da escrita à mão
M¦SOFTWARE\Policies\Microsoft\Windows\AppPrivacy¦LetAppsRunInBackground¦Permissões dos aplicativos¦Aplicativos em segundo plano
M¦SOFTWARE\Policies\Microsoft\Windows\AppPrivacy¦LetAppsActivateWithVoice¦Permissões dos aplicativos¦Ativação por voz
M¦SOFTWARE\Policies\Microsoft\WindowsInkWorkspace¦AllowWindowsInkWorkspace¦Windows Ink¦Espaço da caneta
M¦SOFTWARE\Policies\Microsoft\WindowsInkWorkspace¦AllowSuggestedAppsInWindowsInkWorkspace¦Windows Ink¦Aplicativos sugeridos para caneta
M¦SOFTWARE\Policies\Microsoft\Biometrics¦Enabled¦Biometria¦Rosto e digital
M¦SOFTWARE\Policies\Microsoft\Windows\LocationAndSensors¦DisableLocation¦Localização¦Serviço de localização
M¦SOFTWARE\Policies\Microsoft\Windows\LocationAndSensors¦DisableWindowsLocationProvider¦Localização¦Localização pelo Windows
M¦SOFTWARE\Policies\Microsoft\FindMyDevice¦AllowFindMyDevice¦Localização¦Localizar meu dispositivo
M¦SOFTWARE\Policies\Microsoft\Windows\Messaging¦AllowMessageSync¦Mensagens¦Cópia das mensagens na nuvem
M¦SOFTWARE\Policies\Microsoft\Windows\System¦AllowClipboardHistory¦Área de transferência¦Histórico do Win + V
M¦SOFTWARE\Policies\Microsoft\Windows\System¦AllowCrossDeviceClipboard¦Área de transferência¦Copiar e colar entre aparelhos
M¦SOFTWARE\Policies\Microsoft\Speech¦AllowSpeechModelUpdate¦Digitação e voz¦Atualização dos modelos de fala
M¦SOFTWARE\Policies\Microsoft\Windows\System¦EnableActivityFeed¦Histórico de atividades¦Linha do tempo
M¦SOFTWARE\Policies\Microsoft\Windows\System¦EnableCdp¦Histórico de atividades¦Ligação entre aparelhos
M¦SOFTWARE\Policies\Microsoft\Windows\GameDVR¦AllowGameDVR¦Jogos¦Gravação de jogos
M¦SOFTWARE\Policies\Microsoft\Windows\Windows Feeds¦EnableFeeds¦Notícias e widgets¦Notícias na barra de tarefas
M¦SOFTWARE\Policies\Microsoft\Dsh¦AllowNewsAndInterests¦Notícias e widgets¦Widgets
U¦Software\Policies\Microsoft\Windows\WindowsCopilot¦TurnOffWindowsCopilot¦Inteligência artificial¦Copilot
M¦SOFTWARE\Policies\Microsoft\Windows\WindowsAI¦DisableAIDataAnalysis¦Inteligência artificial¦Recall no PC inteiro
U¦SOFTWARE\Policies\Microsoft\Windows\WindowsAI¦DisableAIDataAnalysis¦Inteligência artificial¦Recall na sua conta
M¦SOFTWARE\Policies\Microsoft\Edge¦HubsSidebarEnabled¦Microsoft Edge¦Barra lateral
M¦SOFTWARE\Policies\Microsoft\Edge¦PersonalizationReportingEnabled¦Microsoft Edge¦Anúncios com base na navegação
M¦SOFTWARE\Policies\Microsoft\Edge¦MetricsReportingEnabled¦Microsoft Edge¦Estatísticas de uso
M¦SOFTWARE\Policies\Microsoft\Edge¦UserFeedbackAllowed¦Microsoft Edge¦Envio de opinião
M¦SOFTWARE\Policies\Microsoft\Edge¦SpotlightExperiencesAndRecommendationsEnabled¦Microsoft Edge¦Recomendações e destaques
M¦SOFTWARE\Policies\Microsoft\Windows\FileHistory¦Disabled¦Histórico de Arquivos¦Cópia de arquivos do Windows
M¦SOFTWARE\Policies\Microsoft\MRT¦DontOfferThroughWUAU¦Segurança¦Ferramenta de remoção de vírus pelo Windows Update
U¦Software\Policies\Microsoft\Windows\Explorer¦DisableSearchBoxSuggestions¦Pesquisa¦Sugestões da busca na sua conta
M¦SOFTWARE\Policies\Microsoft\Windows\Explorer¦DisableSearchBoxSuggestions¦Pesquisa¦Sugestões da busca no PC inteiro
M¦SOFTWARE\Policies\Microsoft\Windows\Explorer¦HideRecommendedSection¦Menu Iniciar¦Área Recomendado
M¦SOFTWARE\Policies\Microsoft\Windows Defender¦DisableAntiSpyware¦Antivírus do Windows¦Antivírus desligado
M¦SOFTWARE\Policies\Microsoft\Windows Defender\Real-Time Protection¦DisableRealtimeMonitoring¦Antivírus do Windows¦Proteção em tempo real
M¦SOFTWARE\Policies\Microsoft\Windows Defender\Real-Time Protection¦DisableBehaviorMonitoring¦Antivírus do Windows¦Análise de comportamento
M¦SOFTWARE\Policies\Microsoft\Windows Defender\Real-Time Protection¦DisableIOAVProtection¦Antivírus do Windows¦Verificação de arquivos baixados
M¦SOFTWARE\Policies\Microsoft\Windows Defender\Real-Time Protection¦DisableOnAccessProtection¦Antivírus do Windows¦Verificação ao abrir arquivos
M¦SOFTWARE\Policies\Microsoft\Windows Defender¦DisableRoutinelyTakingAction¦Antivírus do Windows¦Correção automática de ameaças
M¦SOFTWARE\Policies\Microsoft\Windows Defender\Spynet¦SpynetReporting¦Antivírus do Windows¦Proteção pela nuvem
M¦SOFTWARE\Policies\Microsoft\Windows Defender\Spynet¦SubmitSamplesConsent¦Antivírus do Windows¦Envio de amostras
M¦SOFTWARE\Policies\Microsoft\Windows Defender¦PUAProtection¦Antivírus do Windows¦Bloqueio de programas indesejados
M¦SOFTWARE\Policies\Microsoft\Windows Defender\Spynet¦DisableBlockAtFirstSeen¦Antivírus do Windows¦Bloqueio à primeira vista
M¦SOFTWARE\Policies\Microsoft\WindowsFirewall\DomainProfile¦EnableFirewall¦Firewall¦Firewall em rede de empresa
M¦SOFTWARE\Policies\Microsoft\WindowsFirewall\StandardProfile¦EnableFirewall¦Firewall¦Firewall em rede particular
M¦SOFTWARE\Policies\Microsoft\WindowsFirewall\PublicProfile¦EnableFirewall¦Firewall¦Firewall em rede pública
M¦SOFTWARE\Policies\Microsoft\WindowsFirewall\DomainProfile¦DisableNotifications¦Firewall¦Avisos em rede de empresa
M¦SOFTWARE\Policies\Microsoft\Windows NT\Terminal Services¦fDenyTSConnections¦Área de Trabalho Remota¦Conexões remotas
M¦SOFTWARE\Policies\Microsoft\Windows NT\Terminal Services¦UserAuthentication¦Área de Trabalho Remota¦Senha antes de conectar
M¦SOFTWARE\Policies\Microsoft\Windows NT\Terminal Services¦MinEncryptionLevel¦Área de Trabalho Remota¦Nível de criptografia
M¦SOFTWARE\Policies\Microsoft\Windows NT\Terminal Services¦fAllowToGetHelp¦Assistência Remota¦Pedir ajuda remota
M¦SOFTWARE\Policies\Microsoft\Windows NT\Terminal Services¦fAllowUnsolicited¦Assistência Remota¦Oferta de ajuda sem convite
M¦SOFTWARE\Policies\Microsoft\Windows\Network Connections¦NC_ShowSharedAccessUI¦Rede¦Compartilhamento da internet
M¦SOFTWARE\Policies\Microsoft\Windows\WcmSvc\GroupPolicy¦fMinimizeConnections¦Rede¦Conexões ao mesmo tempo
M¦SOFTWARE\Policies\Microsoft\Windows NT\DNSClient¦DoHPolicy¦Rede¦DNS criptografado
M¦SOFTWARE\Policies\Microsoft\Windows\System¦EnableFontProviders¦Rede¦Fontes baixadas da internet
M¦SOFTWARE\Policies\Microsoft\Windows\NetworkConnectivityStatusIndicator¦NoActiveProbe¦Rede¦Teste de internet do Windows
M¦SOFTWARE\Policies\Microsoft\Power\PowerSettings¦HibernateEnabled¦Energia¦Hibernação
M¦SOFTWARE\Policies\Microsoft\Power\PowerSettings¦AllowStandby¦Energia¦Suspensão
M¦SOFTWARE\Policies\Microsoft\Power\PowerSettings\0e796bdb-100d-47d6-a2d5-f7d2daa51f51¦ACSettingIndex¦Energia¦Senha ao acordar
M¦SOFTWARE\Policies\Microsoft\Windows\DeviceInstall\Restrictions¦DenyUnspecified¦Dispositivos¦Instalação de dispositivos
M¦SOFTWARE\Policies\Microsoft\Windows\DeviceInstall\Restrictions¦DenyRemovableDevices¦Dispositivos¦Dispositivos removíveis
M¦SOFTWARE\Policies\Microsoft\Windows\RemovableStorageDevices\{53f5630d-b6bf-11d0-94f2-00a0c91efb8b}¦Deny_Write¦Dispositivos¦Gravação em pendrives
M¦SOFTWARE\Policies\Microsoft\Windows\Personalization¦NoLockScreen¦Tela de bloqueio¦Tela de bloqueio
M¦SOFTWARE\Policies\Microsoft\Windows\Personalization¦NoLockScreenCamera¦Tela de bloqueio¦Câmera na tela de bloqueio
M¦SOFTWARE\Policies\Microsoft\Windows\Personalization¦NoLockScreenSlideshow¦Tela de bloqueio¦Apresentação de imagens
M¦SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization¦DODownloadMode¦Entrega de atualizações¦Atualizações entre PCs
M¦SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization¦DOMaxUploadBandwidth¦Entrega de atualizações¦Limite de envio
U¦Software\Policies\Microsoft\Windows\CurrentVersion\PushNotifications¦NoToastApplicationNotification¦Notificações¦Avisos na tela
U¦Software\Policies\Microsoft\Windows\CurrentVersion\QuietHours¦AllowCalls¦Notificações¦Chamadas no horário silencioso
M¦SOFTWARE\Policies\Microsoft\Windows\System¦DisableLockScreenAppNotifications¦Notificações¦Avisos na tela de bloqueio
U¦Software\Policies\Microsoft\Windows\CloudContent¦DisableWindowsSpotlightFeatures¦Destaques do Windows¦Destaques do Windows
U¦Software\Policies\Microsoft\Windows\CloudContent¦DisableThirdPartySuggestions¦Destaques do Windows¦Sugestões de outras empresas
U¦Software\Policies\Microsoft\Windows\CloudContent¦DisableWindowsSpotlightOnActionCenter¦Destaques do Windows¦Destaques na central de ações
U¦Software\Policies\Microsoft\Windows\CloudContent¦DisableWindowsSpotlightOnSettings¦Destaques do Windows¦Destaques nas Configurações
U¦Software\Policies\Microsoft\Windows\CloudContent¦DisableTailoredExperiencesWithDiagnosticData¦Destaques do Windows¦Ofertas baseadas no uso
M¦SOFTWARE\Policies\Microsoft\Windows\Maps¦AutoDownloadAndUpdateMapData¦Mapas offline¦Download automático dos mapas
M¦SOFTWARE\Policies\Microsoft\Windows\Maps¦AllowUntriggeredNetworkTrafficOnSettingsPage¦Mapas offline¦Uso da internet pelos mapas
M¦SOFTWARE\Policies\Microsoft\Windows NT\Printers¦RegisterSpoolerRemoteRpcEndPoint¦Impressão¦Acesso remoto à fila de impressão
M¦SOFTWARE\Policies\Microsoft\Windows NT\Printers¦DisableWebPnPDownload¦Impressão¦Drivers de impressora pela internet
M¦SOFTWARE\Policies\Microsoft\Windows\ScheduledDiagnostics¦EnabledExecution¦Manutenção¦Diagnósticos agendados
M¦SOFTWARE\Policies\Microsoft\Windows\Defrag¦DisableDefrag¦Manutenção¦Desfragmentação agendada
M¦SOFTWARE\Policies\Microsoft\Windows\CloudContent¦DisableWindowsConsumerFeatures¦Aplicativos do fabricante¦Aplicativos incluídos pela Microsoft
U¦Software\Policies\Microsoft\Windows\CloudContent¦ContentDeliveryAllowed¦Aplicativos do fabricante¦Entrega de conteúdo promocional
U¦Software\Policies\Microsoft\Windows\CloudContent¦SubscribedContent-338388Enabled¦Aplicativos do fabricante¦Sugestões no menu Iniciar
U¦Software\Policies\Microsoft\Windows\CloudContent¦SilentInstalledAppsEnabled¦Aplicativos do fabricante¦Instalação silenciosa de aplicativos
M¦SOFTWARE\Policies\Microsoft\Windows\CloudContent¦PreInstalledAppsEnabled¦Aplicativos do fabricante¦Aplicativos do fabricante
M¦SOFTWARE\Policies\Microsoft\Windows\CloudContent¦PreInstalledAppsEverEnabled¦Aplicativos do fabricante¦Histórico de aplicativos do fabricante
M¦SOFTWARE\Policies\Microsoft\Windows\GameDVR¦AllowBroadcasting¦Jogos¦Transmissão de jogos
M¦SOFTWARE\Policies\Microsoft\Windows\GameDVR¦AllowGameMode¦Jogos¦Modo de Jogo
U¦Software\Policies\Microsoft\Windows\GameDVR¦AppCaptureEnabled¦Jogos¦Captura da Game Bar
U¦Software\Policies\Microsoft\Windows\GameDVR¦GameBarShowStartupPanel¦Jogos¦Apresentação da Game Bar
M¦SOFTWARE\Policies\Microsoft\office\16.0\common\officeupdate¦enableautomaticupdates¦Microsoft Office¦Atualização automática
U¦Software\Policies\Microsoft\office\common\clienttelemetry¦SendTelemetry¦Microsoft Office¦Coleta de dados
U¦Software\Policies\Microsoft\office\16.0\common\privacy¦disconnectedstate¦Microsoft Office¦Recursos conectados
M¦SOFTWARE\Policies\Microsoft\office\16.0\common\linkedin¦AllowLinkedInFeatures¦Microsoft Office¦Integração com o LinkedIn
U¦Software\Policies\Microsoft\office\16.0\common\privacy¦controllerconnectedservicesenabled¦Microsoft Office¦Serviços conectados opcionais
U¦Software\Policies\Microsoft\office\16.0\common\feedback¦enabled¦Microsoft Office¦Envio de opinião
M¦SOFTWARE\Policies\Google\Chrome¦MetricsReportingEnabled¦Google Chrome¦Estatísticas de uso
M¦SOFTWARE\Policies\Google\Chrome¦SafeBrowsingProtectionLevel¦Google Chrome¦Navegação segura
M¦SOFTWARE\Policies\Google\Chrome¦TranslateEnabled¦Google Chrome¦Tradução de páginas
M¦SOFTWARE\Policies\Google\Chrome¦SearchSuggestEnabled¦Google Chrome¦Sugestões de busca
M¦SOFTWARE\Policies\Google\Chrome¦SpellCheckServiceEnabled¦Google Chrome¦Corretor ortográfico online
M¦SOFTWARE\Policies\Google\Chrome¦SyncDisabled¦Google Chrome¦Sincronização da conta
M¦SOFTWARE\Policies\Google\Chrome¦BackgroundModeEnabled¦Google Chrome¦Execução em segundo plano
M¦SOFTWARE\Policies\Google\Chrome¦NetworkPredictionOptions¦Google Chrome¦Carregamento antecipado de páginas
M¦SOFTWARE\Policies\Google\Update¦AutoUpdateCheckPeriodMinutes¦Google Chrome¦Intervalo das atualizações
M¦SOFTWARE\Policies\Mozilla\Firefox¦DisableTelemetry¦Mozilla Firefox¦Coleta de dados
M¦SOFTWARE\Policies\Mozilla\Firefox¦DisableFirefoxStudies¦Mozilla Firefox¦Estudos da Mozilla
M¦SOFTWARE\Policies\Mozilla\Firefox¦DisablePocket¦Mozilla Firefox¦Integração com o Pocket
M¦SOFTWARE\Policies\Mozilla\Firefox¦DisableDefaultBrowserAgent¦Mozilla Firefox¦Verificador de navegador padrão
M¦SOFTWARE\Policies\Mozilla\Firefox¦DontCheckDefaultBrowser¦Mozilla Firefox¦Pergunta sobre navegador padrão
M¦SOFTWARE\Policies\Mozilla\Firefox¦DisableFormHistory¦Mozilla Firefox¦Histórico de formulários
M¦SOFTWARE\Policies\Adobe\Acrobat Reader\DC\FeatureLockDown¦bUpdater¦Adobe¦Atualização do Reader
M¦SOFTWARE\Policies\Adobe\Acrobat Reader\DC\FeatureLockDown¦bUsageMeasurement¦Adobe¦Estatísticas de uso
M¦SOFTWARE\Policies\Adobe\Acrobat Reader\DC\FeatureLockDown\cServices¦bToggleAdobeDocumentServices¦Adobe¦Serviços online
M¦SOFTWARE\Policies\Adobe\Adobe Acrobat\DC\FeatureLockDown¦bUpdater¦Adobe¦Atualização do Acrobat Pro
M¦SOFTWARE\Policies\Microsoft\Edge¦StartupBoostEnabled¦Microsoft Edge¦Início rápido
M¦SOFTWARE\Policies\Microsoft\Edge¦BackgroundModeEnabled¦Microsoft Edge¦Execução em segundo plano
M¦SOFTWARE\Policies\Microsoft\Edge¦EdgeShoppingAssistantEnabled¦Microsoft Edge¦Assistente de compras
M¦SOFTWARE\Policies\Microsoft\Edge¦SearchSuggestEnabled¦Microsoft Edge¦Sugestões de busca
M¦SOFTWARE\Policies\Microsoft\Edge¦SendSiteInfoToImproveServices¦Microsoft Edge¦Envio dos sites visitados
M¦SOFTWARE\Policies\Microsoft\Edge¦NetworkPredictionOptions¦Microsoft Edge¦Carregamento antecipado de páginas
M¦SOFTWARE\Policies\Microsoft\Edge¦AutoImportAtFirstRun¦Microsoft Edge¦Importação no primeiro uso
M¦SOFTWARE\Policies\Microsoft\Edge¦SyncDisabled¦Microsoft Edge¦Sincronização da conta
M¦SOFTWARE\Policies\Microsoft\Edge¦ResolveNavigationErrorsUseWebService¦Microsoft Edge¦Ajuda online em erros de página
M¦SOFTWARE\Policies\Microsoft\Edge¦CopilotCDPPageContext¦Microsoft Edge¦Leitura da página pelo Copilot
M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DisableOSUpgrade¦Windows Update¦Troca de versão do Windows
M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DeferFeatureUpdates¦Windows Update¦Adiar novas versões
M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦DeferQualityUpdates¦Windows Update¦Adiar correções mensais
M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦SetActiveHoursStart¦Windows Update¦Início do horário de uso
M¦SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate¦SetActiveHoursEnd¦Windows Update¦Fim do horário de uso
M¦SOFTWARE\Policies\Microsoft\WindowsStore¦RemoveWindowsStore¦Microsoft Store¦Acesso à loja
M¦SOFTWARE\Policies\Microsoft\WindowsStore¦DisableStoreApps¦Microsoft Store¦Aplicativos da loja
M¦SOFTWARE\Policies\Microsoft\Windows\DataCollection¦AllowDeviceNameInTelemetry¦Coleta de dados¦Nome do PC no diagnóstico
M¦SOFTWARE\Policies\Microsoft\Windows\DataCollection¦LimitDiagnosticLogCollection¦Coleta de dados¦Registros de diagnóstico
M¦SOFTWARE\Policies\Microsoft\Windows\DataCollection¦LimitDumpCollection¦Coleta de dados¦Cópias de memória após falhas
M¦SOFTWARE\Policies\Microsoft\Windows\DataCollection¦AllowCommercialDataPipeline¦Coleta de dados¦Envio de dados para empresas
M¦SOFTWARE\Policies\Microsoft\Windows\DataCollection¦DisableEnterpriseAuthProxy¦Coleta de dados¦Diagnóstico por proxy autenticado
M¦SOFTWARE\Policies\Microsoft\Windows\AppPrivacy¦LetAppsAccessCamera¦Permissões dos aplicativos¦Câmera
M¦SOFTWARE\Policies\Microsoft\Windows\AppPrivacy¦LetAppsAccessMicrophone¦Permissões dos aplicativos¦Microfone
M¦SOFTWARE\Policies\Microsoft\Windows\AppPrivacy¦LetAppsAccessLocation¦Permissões dos aplicativos¦Localização
M¦SOFTWARE\Policies\Microsoft\Windows\AppPrivacy¦LetAppsAccessContacts¦Permissões dos aplicativos¦Contatos
M¦SOFTWARE\Policies\Microsoft\Windows\AppPrivacy¦LetAppsAccessCalendar¦Permissões dos aplicativos¦Calendário
M¦SOFTWARE\Policies\Microsoft\Windows\AppPrivacy¦LetAppsAccessNotifications¦Permissões dos aplicativos¦Notificações
M¦SOFTWARE\Policies\Microsoft\Windows\AppPrivacy¦LetAppsAccessAccountInfo¦Permissões dos aplicativos¦Dados da conta
M¦SOFTWARE\Policies\Microsoft\Windows\AppPrivacy¦LetAppsAccessCallHistory¦Permissões dos aplicativos¦Histórico de chamadas
M¦SOFTWARE\Policies\Microsoft\Windows\AppPrivacy¦LetAppsAccessEmail¦Permissões dos aplicativos¦E-mail
M¦SOFTWARE\Policies\Microsoft\Windows\AppPrivacy¦LetAppsAccessMessaging¦Permissões dos aplicativos¦Mensagens
M¦SOFTWARE\Policies\Microsoft\Windows\AppPrivacy¦LetAppsAccessRadios¦Permissões dos aplicativos¦Wi-Fi e Bluetooth
M¦SOFTWARE\Policies\Microsoft\Windows\AppPrivacy¦LetAppsAccessTasks¦Permissões dos aplicativos¦Tarefas
M¦SOFTWARE\Policies\Microsoft\Windows\AppPrivacy¦LetAppsGetDiagnosticInfo¦Permissões dos aplicativos¦Diagnóstico de outros aplicativos
M¦SOFTWARE\Policies\Microsoft\Teams¦DisableAutoStart¦Microsoft Teams¦Abertura junto com o Windows
M¦SOFTWARE\Policies\Microsoft\Windows\OneDrive¦PreventNetworkTrafficPreUserSignIn¦OneDrive¦Uso da internet antes do login
M¦SOFTWARE\Policies\Microsoft\Windows\OneDrive¦DisablePersonalSync¦OneDrive¦Conta pessoal
M¦SOFTWARE\Policies\Microsoft\FVE¦RequireDeviceEncryption¦BitLocker¦Criptografia obrigatória
M¦SOFTWARE\Policies\Microsoft\FVE¦OSRecovery¦BitLocker¦Recuperação do disco do Windows
M¦SOFTWARE\Policies\Microsoft\Windows\System¦AllowDomainPINLogon¦Contas¦PIN em conta de empresa
M¦SOFTWARE\Policies\Microsoft\WMDRM¦DisableOnline¦Mídia¦Licenças de mídia pela internet
M¦SOFTWARE\Policies\Microsoft\WindowsMediaPlayer¦PreventCodecDownload¦Mídia¦Download de codecs";
}

// ---------- 2.5 • internet ----------
// Método do teste da Cloudflare (@cloudflare/speedtest 1.18, licença MIT): mesma sequência de arquivos, latência pela
// primeira resposta menos o tempo do servidor, percentil 90 na velocidade, mediana na latência e a mesma nota AIM.
