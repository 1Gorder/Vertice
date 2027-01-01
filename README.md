# Vértice

Programa para deixar o Windows pronto depois de formatar: ajustes, privacidade, instalação de programas, teste de internet, temperaturas e backup. Em português, em um único arquivo.

![Tela inicial do Vértice](docs/inicio.png)

## Baixar

**[Baixar o Vértice](https://github.com/1Gorder/Vertice/releases/latest/download/Vertice.exe)** para Windows 10 ou 11 de 64 bits. Não precisa instalar.

Na primeira vez, o Windows pode mostrar "O Windows protegeu o computador", porque o programa não tem assinatura paga. Se você baixou por este link, clique em **Mais informações** e em **Executar assim mesmo**. Depois disso, o próprio Vértice avisa quando há versão nova.

## O que ele faz

- **Se adapta ao PC:** identifica processador, vídeo, memória, discos, monitor e notebook, e só recomenda o que combina com a máquina.
- **Ajustes do Windows** para desempenho, privacidade e aparência. Os valores anteriores ficam guardados e dá para desligar cada um.
- **Teste de internet** com download, upload, latência, variação e perda, no mesmo método do site da Cloudflare.
- **Estabilidade e DNS:** mostra se a queda vem da sua casa ou da operadora e compara servidores.
- **Hardware:** temperatura e uso da placa de vídeo, do processador e dos discos.
- **Programas:** instala em lote e remove os que vêm com o Windows.
- **Backup** do perfil do PC e dos saves dos jogos.

## Antes de usar

Alguns ajustes mudam partes importantes do Windows e estão marcados como **Cuidado**. Leia a descrição antes. O Vértice tenta criar um ponto de restauração, mas isso não substitui uma cópia dos seus arquivos.

O Vértice não envia dados seus para os autores. Ele acessa a internet para o que você pede, como medir a conexão ou baixar programas, e para perguntar ao GitHub se há versão nova.

## Compilar

Requer Windows e PowerShell 7.4 ou mais novo:

```powershell
pwsh build/Compilar.ps1
```

O programa sai em `saida/Vertice.exe`. Os testes rodam antes. Cada versão publicada é compilada pelo GitHub a partir deste código.

## Créditos e licença

O Vértice é software livre, sob a [AGPL-3.0](LICENSE).

- **[RyTuneX](https://github.com/rayenghanmi/RyTuneX)**, de Rayen Ghanmi e colaboradores, AGPL-3.0: parte dos ajustes, das políticas e da leitura de estados foi adaptada dele, a partir da versão 1.8.1. Os textos, os grupos e a forma de gravar, conferir e desfazer foram refeitos no Vértice em dezembro de 2026 e janeiro de 2027.
- **[@cloudflare/speedtest](https://github.com/cloudflare/speedtest)**, MIT: método do teste de velocidade.
- **[PawnIO.Modules](https://github.com/namazso/PawnIO.Modules)**, de namazso, LGPL-2.1: leitura da temperatura do processador.
- **[Lucide](https://lucide.dev)**, ISC: ícones.

Os textos completos das licenças estão no programa, em Configurações > Licenças.
