<div align="center">
  <img src="assets/banner.png" alt="LED Controller" width="520" />

  <p>
    <a href="https://github.com/luanwolf/LedController/releases/latest"><img alt="Versão" src="https://img.shields.io/github/v/release/luanwolf/LedController?label=vers%C3%A3o&color=00A5CC&style=flat-square" /></a>
    <img alt="Plataforma" src="https://img.shields.io/badge/Windows-11-0078D4?style=flat-square&logo=windows&logoColor=white" />
    <img alt="C#" src="https://img.shields.io/badge/C%23-WinForms-512BD4?style=flat-square&logo=dotnet&logoColor=white" />
    <img alt="Tamanho" src="https://img.shields.io/badge/tamanho-~370%20KB-2b3140?style=flat-square" />
    <a href="LICENSE"><img alt="Licença" src="https://img.shields.io/badge/licença-GPL--2.0--or--later-2b3140?style=flat-square" /></a>
  </p>
</div>

Troque a cor e o efeito dos LEDs das memórias RAM, do SSD XPG SPECTRIX S40G, do teclado Philco PKB92 e do mouse HyperX Pulsefire Core pelo mesmo app, sem instalar o programa do
fabricante.

**Por enquanto ele funciona com poucos aparelhos.** Confira a lista antes de baixar.

Feito por **Heyash**.

![Tela das memórias no LED Controller](assets/memorias.png)

## O que funciona e o que não funciona

### Funciona

| Aparelho | Do que precisa | Onde foi testado |
| --- | --- | --- |
| Memórias RAM com chip de LED ENE ("Aura") | Placa-mãe **AMD** e o driver [PawnIO](https://pawnio.eu/) | 4 pentes GeIL DDR4 numa ASUS PRIME X370-A. Outras marcas usam o mesmo chip e podem funcionar, mas ainda não foram testadas |
| SSD XPG SPECTRIX S40G | Permissão de administrador ao aplicar | Ainda não foi testado num SSD de verdade. Usa os mesmos comandos do OpenRGB |
| Teclado Philco PKB92 | Só o cabo USB | Um teclado. Os efeitos funcionam, mas ainda falta conferir se todas as cores saem certas |
| Mouse HyperX Pulsefire Core (`03F0:0D8F`, da época HP) | Só o cabo USB e o app aberto, nem que seja na bandeja. Fechado, o mouse volta à luz salva nele | Um mouse. Tem só cor fixa e desligado |
| Mouse HyperX Pulsefire Core (`0951:16DE`, da época Kingston) e Pulsefire FPS Pro | Igual ao de cima | Ainda não foram testados. Usam os mesmos comandos do OpenRGB |

### NÃO funciona

| Aparelho | Por quê |
| --- | --- |
| Memórias em placa-mãe **Intel** | O app só consegue acessar as memórias em placas AMD |
| Memórias com outro chip, como as da Corsair | Cada chip usa comandos diferentes |
| Qualquer teclado que não seja o PKB92 | Outras marcas usam o mesmo código USB (`258A:0016`), mas com comandos diferentes. O app confere antes e bloqueia os que não são compatíveis |
| Outros mouses, headsets e mousepads | Nenhum outro modelo tem suporte, nem os outros Pulsefire, como o Surge e o Dart |
| LEDs da placa-mãe e fitas ligadas nela | Sem suporte, inclusive em placas com Aura, Mystic Light ou RGB Fusion |
| Placa de vídeo | Sem suporte |
| Outros SSDs e HDs com LED | Sem suporte |
| Fans e water cooler | Sem suporte. Os que têm controle remoto ou cor fixa nem aparecem para o Windows, porque o PC só manda energia para eles |

> [!WARNING]
> O app reconhece mais de 2 mil modelos com LED e mostra o seu na lista mesmo quando não consegue controlar. Só os
> aparelhos da tabela _Funciona_ podem ser ajustados.

Se o seu ficou de fora, você pode [pedir suporte pelo próprio app](#pedir-suporte-a-um-aparelho).

## Começando

1. Baixe o `LedController.zip` na [página de releases](https://github.com/luanwolf/LedController/releases/latest).
2. Extraia e abra o `LedController.exe`. Não precisa de administrador.
3. Leia o aviso e clique em _Entendi, continuar_. O app se instala em `%LOCALAPPDATA%\Programs\LedController` e cria um
   atalho no Menu Iniciar. Depois disso você já pode apagar o zip.
4. Se for controlar as memórias, instale também o driver [PawnIO](https://pawnio.eu/).
5. Escolha o aparelho à esquerda, ajuste a luz e clique em **Aplicar**. Nas memórias, o Windows pede permissão de
   administrador toda vez.

> [!TIP]
> O app procura versão nova aqui no GitHub sempre que abre. Quando encontra, ele baixa, confere o arquivo (SHA-256) e
> passa a usar a versão nova na próxima vez que você abrir. Se preferir, desligue em _Opções > Atualizar sozinho_.
> Para não esperar, clique em **Procurar** no cartão da versão, em _Opções_: o app pergunta antes, atualiza e abre de novo sozinho.

## O que dá pra fazer

### Em cada aparelho

| Ajuste | Detalhe |
| --- | --- |
| Efeito | São 10 nas memórias e 14 no teclado, como cor fixa, respiração e arco-íris. No mouse, só cor fixa. Também dá para desligar a luz |
| Cor | Escolha no seletor, use uma das 8 cores prontas ou digite o código hexadecimal |
| Velocidade | 5 níveis nas memórias e 4 no teclado |
| Inverter direção | Só nas memórias, e só nos efeitos que se movem |
| Renomear | Para trocar nomes genéricos, como "Usb Gaming Keyboard" |

![Tela do teclado com a cor aberta](assets/teclado.png)

### Nas opções

| Opção | Detalhe |
| --- | --- |
| Tema escuro | Desligue para usar o tema claro |
| Animações | Liga ou desliga as transições da tela |
| Iniciar com o Windows | O app abre escondido, ao lado do relógio |
| Minimizar e fechar para a bandeja | A janela some e o app continua aberto ao lado do relógio |
| Atualizar sozinho | Procura versão nova sempre que o app abre |
| Pedir suporte a um aparelho | Abre um pedido aqui no GitHub, já preenchido |
| Relatório da busca | Copia a lista de peças que o app encontrou |
| Versão | Mostra a versão. **Procurar** busca uma versão nova e, se você aceitar, atualiza e reabre o app |
| Remover o app | Apaga o app, o atalho e as configurações |

### Pedir suporte a um aparelho

<p align="center">
  <img src="assets/pedido.png" alt="Janela de pedido de suporte" width="460" />
</p>

1. Em _Opções_, clique em **Pedir** e escolha o aparelho.
2. Leia o texto que vai no pedido e clique em **Abrir no GitHub**.
3. Na página, complete a marca, o modelo e o link do programa do fabricante. Depois é só enviar.

O texto leva os códigos do aparelho, a versão do Windows e a lista de peças do PC, que é o que eu preciso para começar a
olhar. Não posso prometer que vai dar certo, porque nem sempre dá para descobrir os comandos de um modelo.

## Privacidade

<p align="center">
  <img src="assets/aviso.png" alt="Aviso da primeira abertura" width="460" />
</p>

Para encontrar os LEDs, o app lê o nome, o modelo e o código das peças do computador. Ele não abre seus arquivos e não
guarda número de série, nome do PC nem nome de usuário. Essa lista fica no seu computador e não é compartilhada com
terceiros.

A internet só é usada para procurar versão nova no GitHub, que nessa hora vê o seu IP, como qualquer site.

A lista de peças só sai do PC se você fizer um pedido de suporte. O GitHub recebe o texto quando a página abre, e o pedido
fica público depois que você envia.

## Dicas do dia a dia

- **As memórias não mudaram de cor:** feche outros programas de RGB ou de monitoramento, como Armoury Crate, OpenRGB e
  HWiNFO, e tente de novo. Eles usam o mesmo acesso às memórias e um atrapalha o outro.
- **O teclado não mudou de cor:** feche o programa da Philco, clique em _Buscar aparelhos_ e aplique outra vez.
- **Seu aparelho não está na lista:** ela só mostra peças em que o app reconheceu LED. Para ver todas, copie o relatório em
  _Opções_.
- **Para instalar uma versão manualmente:** feche o app em _Sair_, no ícone ao lado do relógio, e abra o
  `LedController.exe` novo. Suas configurações continuam.

> [!IMPORTANT]
> Aplicar uma cor no teclado **apaga as cores personalizadas** que estavam salvas nele, e o app não consegue recuperar.
>
> O Windows pode mostrar o aviso do SmartScreen na primeira vez, porque o `.exe` não tem assinatura digital. Clique em
> _Mais informações_ e depois em _Executar assim mesmo_.
>
> O app não tem garantia. Ele confere o chip antes de gravar qualquer coisa, mas o uso é por sua conta e risco.
>
> Achou um bug? Abra uma [issue](https://github.com/luanwolf/LedController/issues) contando o que você fez, qual é a versão
> do Windows e o que aparece em _Opções > Relatório da busca_.

## Desinstalar

Procure _LED Controller_ em **Configurações do Windows > Aplicativos > Aplicativos instalados** e clique em _Desinstalar_,
ou use _Remover o app_ nas opções. Isso apaga o app, o atalho e as configurações. Os LEDs ficam como estão, e o driver
PawnIO precisa ser removido separadamente.

## Desenvolvimento

<details>
<summary>Compilar e publicar o projeto</summary>

### Pré-requisitos

Para compilar, nada. O compilador C# do .NET Framework 4 já vem no Windows
(`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`). Para publicar releases, é preciso ter o
[GitHub CLI](https://cli.github.com/) (`gh`) logado.

### Compilando

```powershell
.\build.ps1
```

Esse comando roda os testes e gera o `LedController.exe` na raiz. Os testes usam chips simulados e não mexem em nenhum LED.
Se você abrir esse exe, ele substitui a cópia instalada, então feche o app antes.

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
  Mouse.cs         # protocolo do HyperX Pulsefire Core
  Updater.cs       # atualização pela última release do GitHub
tests/SelfTest.cs  # testes, rodados pelo build.ps1
devices.txt        # modelos com LED conhecidos, extraídos do OpenRGB
SmbusPIIX4.bin     # módulo assinado do PawnIO para o SMBus das placas AMD
build.ps1          # testa e compila
release.ps1        # publica uma versão
make-banner.ps1    # desenha o banner deste README
```

### Como funciona

A busca lê o que o Windows já sabe sobre as peças (WMI e SetupAPI) e compara com o `devices.txt`, sem mandar nenhum comando
aos aparelhos.

Nas memórias, o acesso ao SMBus é feito pelo PawnIO. O app só grava nos endereços dos controladores ENE, e só depois de
confirmar a versão do chip. Ele nunca usa os endereços do SPD, onde ficam os dados do pente. Só essa parte roda como
administrador, num processo separado que fecha logo em seguida.

O teclado usa relatórios HID comuns. O app lê o perfil salvo, confere se o formato é o esperado, grava e lê de novo para ter
certeza de que deu certo.

</details>

## Créditos

Este app não existiria sem o [OpenRGB](https://openrgb.org), de Adam Honse (CalcProgrammer1) e colaboradores. O controle das
memórias foi adaptado do código dele, e a lista de modelos também saiu de lá. O acesso às memórias usa o
[PawnIO](https://pawnio.eu/), de namazso, com o módulo PIIX4 de Steve-Tech.

O LED Controller não tem vínculo com esses projetos nem com os fabricantes citados. Os detalhes estão em
[TERCEIROS.md](TERCEIROS.md).

## Licença

[GPL-2.0-or-later](LICENSE), a mesma do OpenRGB. Você pode usar, modificar e redistribuir, mas uma versão modificada que for
distribuída precisa manter essa licença e o código aberto. O `SmbusPIIX4.bin` usa a LGPL-2.1-or-later.
