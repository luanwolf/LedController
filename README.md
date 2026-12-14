<div align="center">
  <img src="assets/banner.png" alt="LED Controller" width="520" />

  <p>
    <a href="https://github.com/luanwolf/LedController/releases/latest"><img alt="Versão" src="https://img.shields.io/github/v/release/luanwolf/LedController?label=versão&color=00A5CC&style=flat-square" /></a>
    <img alt="Plataforma" src="https://img.shields.io/badge/Windows-11-0078D4?style=flat-square&logo=windows&logoColor=white" />
    <img alt="C#" src="https://img.shields.io/badge/C%23-WinForms-512BD4?style=flat-square&logo=dotnet&logoColor=white" />
    <img alt="Tamanho" src="https://img.shields.io/badge/tamanho-~370%20KB-2b3140?style=flat-square" />
    <a href="LICENSE"><img alt="Licença" src="https://img.shields.io/badge/licença-GPL--2.0--or--later-2b3140?style=flat-square" /></a>
  </p>
</div>

Troque a cor e o efeito dos LEDs das memórias RAM e do teclado Philco PKB92 num app só, sem o programa do fabricante.
Você escolhe o aparelho, vê a prévia na tela e clica em **Aplicar**.

**Poucos aparelhos funcionam hoje.** Veja a lista abaixo antes de baixar.

Feito por **Heyash**.

![Tela das memórias no LED Controller](assets/memorias.png)

## O que funciona e o que não funciona

### Funciona

| Aparelho | Condição | Testado? |
| --- | --- | --- |
| Memórias RAM com chip de LED ENE ("Aura") | Placa-mãe **AMD** e driver [PawnIO](https://pawnio.eu/) instalado | Sim, em 4 pentes GeIL DDR4 numa ASUS PRIME X370-A. Outras marcas com o mesmo chip devem funcionar, mas ninguém testou ainda |
| Teclado Philco PKB92 | Ligado por USB. Não precisa de driver | Sim, em um teclado. Os efeitos são aplicados; falta confirmar se todas as cores saem no tom certo |

### NÃO funciona

| Aparelho | Por quê |
| --- | --- |
| Memórias em placa-mãe **Intel** | O app só conhece o caminho das placas AMD |
| Memórias com chip que não seja ENE (Corsair, por exemplo) | Cada chip tem comandos próprios |
| Qualquer teclado que não seja o PKB92 | Há teclados de outras marcas com o mesmo código USB (`258A:0016`). O app confere o formato de comunicação e bloqueia os que não batem |
| Mouse, headset e mousepad | Nenhum modelo tem suporte |
| LEDs da placa-mãe e fitas ligadas nela | Sem suporte, mesmo em placas com Aura, Mystic Light ou RGB Fusion |
| Placa de vídeo | Sem suporte |
| SSD e HD com LED | Sem suporte |
| Fans e water cooler | Sem suporte. Os que têm controle remoto ou cor fixa nem aparecem para o Windows: o PC só fornece energia |

> [!WARNING]
> **Aparecer na lista não quer dizer que funciona.** O app reconhece pelo código mais de 2 mil modelos com LED, para
> dizer o que você tem, mas só controla os da tabela _Funciona_. Nos outros, os ajustes ficam bloqueados.

Tem um aparelho que não funciona? [Peça suporte pelo próprio app](#pedir-suporte-a-um-aparelho).

## Começando

1. Baixe o `LedController.zip` na [página de releases](https://github.com/luanwolf/LedController/releases/latest).
2. Extraia e abra o `LedController.exe`. Não precisa de administrador.
3. Leia o aviso da primeira abertura e clique em _Entendi, continuar_. O app se instala em
   `%LOCALAPPDATA%\Programs\LedController` e cria o atalho no Menu Iniciar. Depois disso, pode apagar o zip.
4. Para controlar as memórias, instale o driver [PawnIO](https://pawnio.eu/). O teclado não precisa dele.
5. Escolha o aparelho à esquerda, ajuste a luz e clique em **Aplicar**. Nas memórias, o Windows pede permissão de
   administrador a cada vez.

> [!TIP]
> Atualização automática: toda vez que abre, o app consulta a última release aqui no GitHub. Se tiver versão nova, ele
> baixa, confere o SHA-256 e troca o arquivo. A versão nova vale na próxima abertura. Dá para desligar em
> _Opções > Atualizar sozinho_.
>
> Quem usava a 0.2.0 só precisa abrir a versão nova uma vez: ela se instala e mantém as configurações.

## O que dá pra fazer

### Em cada aparelho

| Ajuste | Detalhe |
| --- | --- |
| Efeito | 10 nas memórias e 14 no teclado, entre eles cor fixa, respiração, arco-íris e desligado |
| Cor | Seletor, 8 cores prontas ou código hexadecimal. Fica apagada nos efeitos que usam as próprias cores |
| Velocidade | 5 níveis nas memórias, 4 no teclado |
| Inverter direção | Só nas memórias, nos efeitos que se movem |
| Renomear | Troque um nome genérico, como "Usb Gaming Keyboard", pelo que você quiser |

![Tela do teclado com a cor aberta](assets/teclado.png)

### Nas opções

| Opção | Detalhe |
| --- | --- |
| Tema escuro | Alterna entre claro e escuro |
| Animações | Liga ou desliga as transições da tela |
| Iniciar com o Windows | Abre direto na bandeja, ao lado do relógio |
| Minimizar e fechar para a bandeja | O app continua aberto com a janela escondida |
| Atualizar sozinho | Busca versão nova no GitHub |
| Pedir suporte a um aparelho | Abre um pedido já preenchido |
| Relatório da busca | Copia a lista de tudo o que foi encontrado |
| Remover o app | Apaga o app, o atalho e as configurações |

### Pedir suporte a um aparelho

<p align="center">
  <img src="assets/pedido.png" alt="Janela de pedido de suporte" width="460" />
</p>

1. Em _Opções_, clique em **Pedir**. Na tela de um aparelho sem suporte, o botão é **Pedir suporte**.
2. Escolha o aparelho. O app mostra o texto completo do pedido.
3. Clique em **Abrir no GitHub**, complete a marca, o modelo e o link do programa do fabricante, e envie.

O pedido leva os códigos do aparelho, o formato de comunicação USB, a versão do Windows e a lista de peças. É o
necessário para começar a análise. Pedir não garante o suporte: depende de descobrir os comandos daquele modelo.

## Privacidade

<p align="center">
  <img src="assets/aviso.png" alt="Aviso da primeira abertura" width="460" />
</p>

- **O que o app lê:** nome, modelo e código das peças do computador. É assim que ele encontra os LEDs.
- **O que ele não faz:** não abre seus arquivos e não guarda número de série, nome do PC ou do usuário.
- **Para onde vai:** a lugar nenhum. A lista fica no seu computador e nada é compartilhado com terceiros.
- **Internet:** só o GitHub, para procurar versão nova. Como em qualquer site, ele vê o seu IP nessa hora.
- **Pedido de suporte:** é a única situação em que a lista de peças sai do PC, e só se você clicar em _Abrir no GitHub_.
  O GitHub recebe o texto quando a página abre, e ele fica público depois que você envia.

## Dicas do dia a dia

- **As memórias não responderam:** feche outros programas de RGB ou monitoramento (Armoury Crate, OpenRGB, HWiNFO) e
  tente de novo. Dois programas falando com as memórias ao mesmo tempo se atrapalham.
- **O teclado não respondeu:** feche o programa da Philco e clique em _Buscar aparelhos_.
- **O aparelho não aparece na lista:** a lista só mostra peças em que o app reconhece LED. O relatório, em _Opções_,
  traz todas.
- **Instalar uma versão à mão:** feche o app (_Sair_ no ícone ao lado do relógio) e abra o `LedController.exe` novo. Se a
  versão instalada for mais nova que a do arquivo, ela é mantida.

> [!IMPORTANT]
> Aplicar uma cor no teclado **apaga as cores personalizadas** salvas nele. O app não consegue ler essas cores antes,
> então não tem como devolver.
>
> O `.exe` não tem assinatura digital, então o Windows pode mostrar o aviso do SmartScreen na primeira vez. Clique em
> _Mais informações_ e depois em _Executar assim mesmo_.
>
> O app vem sem garantia. Ele confere o chip antes de gravar, mas você usa por sua conta e risco.
>
> Achou um bug? Abra uma [issue](https://github.com/luanwolf/LedController/issues) com os passos, a versão do Windows e
> o texto de _Opções > Relatório da busca_.

## Desinstalar

Em **Configurações do Windows > Aplicativos > Aplicativos instalados**, procure _LED Controller_ e clique em _Desinstalar_.
Ou use _Remover o app_ em _Opções_. Os dois apagam o app, o atalho e as configurações. A luz que já está nos aparelhos não
muda, e o driver PawnIO é removido à parte.

## Desenvolvimento

<details>
<summary>Compilar e publicar o projeto</summary>

### Pré-requisitos

- Nenhum para compilar: o compilador C# do .NET Framework 4 já vem no Windows
  (`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`).
- [GitHub CLI](https://cli.github.com/) (`gh`) logado, só para publicar releases.

### Compilando

```powershell
.\build.ps1
```

Roda os testes de `tests\` e gera o `LedController.exe` na raiz. Os testes usam chips simulados e não mexem em nenhum LED.
Abrir o exe de dentro do projeto instala por cima da cópia instalada (feche o app antes).

### Publicando uma versão

Troque o `AssemblyVersion` em `src\App.cs`, faça o commit e o push, e rode:

```powershell
.\release.ps1 notas.md
```

O script compila, testa e cria a release com o `LedController.zip` (para baixar), o `LedController.exe` e o
`LedController.exe.sha256` (que o atualizador procura). Sem o `.sha256`, os apps instalados não se atualizam.

### Estrutura

```text
src/
  App.cs           # início, janela principal, configurações (registro) e bandeja
  Installer.cs     # instalação por usuário, atalho e entrada em Aplicativos instalados
  Dialogs.cs       # aviso da primeira abertura e pedido de suporte
  Controls.cs      # tema e controles no estilo do Windows 11, e a prévia
  Scanner.cs       # busca de aparelhos e relatório
  Leds.cs          # efeitos, protocolo ENE das memórias e acesso ao PawnIO
  Keyboard.cs      # protocolo do Philco PKB92
  Updater.cs       # atualização pela última release do GitHub
tests/SelfTest.cs  # testes, rodados pelo build.ps1
devices.txt        # modelos com LED conhecidos, extraídos do OpenRGB
SmbusPIIX4.bin     # módulo assinado do PawnIO para o SMBus das placas AMD
build.ps1          # testa e compila
release.ps1        # publica uma versão
make-banner.ps1    # desenha o banner deste README
```

### Como funciona

- **Busca:** lê o que o Windows já sabe (WMI e SetupAPI) e compara com o `devices.txt`. Nenhum comando vai para os aparelhos.
- **Memórias:** o PawnIO dá acesso ao SMBus. O app só grava em endereços de controladores ENE e depois de confirmar a
  versão do chip. Os endereços do SPD, que guardam os dados do pente, nunca são usados.
- **Teclado:** relatórios HID comuns. O app lê o perfil, confere as marcas do formato, grava e lê de novo para confirmar.
- **Administrador:** só o processo curto que fala com as memórias roda elevado. A janela roda como usuário comum.

</details>

## Créditos

Grande parte deste projeto existe por causa do [OpenRGB](https://openrgb.org), de Adam Honse (CalcProgrammer1) e
colaboradores: o controle das memórias foi adaptado do código dele e a lista de modelos foi extraída de lá. O acesso ao
barramento das memórias usa o [PawnIO](https://pawnio.eu/), de namazso, com o módulo PIIX4 de Steve-Tech.

Este é um projeto independente, sem vínculo com eles nem com os fabricantes citados. A lista completa está em
[TERCEIROS.md](TERCEIROS.md).

## Licença

[GPL-2.0-or-later](LICENSE), a mesma do OpenRGB. Você pode usar, modificar e redistribuir. Se distribuir uma versão
modificada, ela precisa continuar com essa licença e com o código-fonte disponível. O `SmbusPIIX4.bin` é
LGPL-2.1-or-later.
