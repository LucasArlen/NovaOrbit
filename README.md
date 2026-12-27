# NovaLauncher

Todos os seus jogos num lugar só, feito para usar do sofá, com o controle. Escuro, silencioso e com a arte de cada jogo no centro da tela.

![Órbita no visual Cinema](docs/cinema.jpg)

## O que ele faz

- **Junta a biblioteca** da Steam, Epic Games, GOG, EA app, Ubisoft Connect, Xbox, emuladores (RPCS3 e shadPS4) e bibliotecas externas já instaladas no PC. O que faltar, você adiciona à mão.
- **Abre e volta sem passar pela área de trabalho.** A capa vira um eclipse enquanto o jogo carrega; ao fechar, você cai de volta no Nova.
- **Menu rápido dentro do jogo**, no botão Xbox (ou PS) ou apertando ⧉ e ☰ juntos: volume, desempenho, voltar para a Órbita, fechar o jogo ou suspender o PC. Fora do jogo, também troca entre console e desktop. Ele não injeta nada no jogo.
- **Três visuais** (Cinema, Planetas e Palco), cor de destaque, fontes, sons, música, capas, logos e fundos trocáveis. A pasta de cada jogo abre pelas Opções.
- **Coleções, favoritos, busca e jogos ocultos.**
- **Modo desktop**, em janela, para quem está no teclado e mouse.
- **Leve com o jogo aberto:** a interface fecha, e só um acompanhante pequeno continua, para contar o tempo e ouvir o menu rápido.

| Planetas | Palco |
|---|---|
| ![Planetas](docs/planetas.jpg) | ![Palco](docs/palco.jpg) |
| **Biblioteca** | **Ajustes** |
| ![Biblioteca](docs/biblioteca.jpg) | ![Ajustes](docs/ajustes.jpg) |

![Abrindo um jogo](docs/abrindo.jpg)

## Requisitos

- Windows 10 (1809 ou mais novo) ou 11, de 64 bits. Não precisa instalar mais nada.
- Controle de Xbox (ou compatível), DualSense ou DualShock 4, por cabo ou Bluetooth. Teclado e mouse também funcionam.
- Os de PlayStation são lidos direto pelo Nova, sem programa extra, mas ainda sem vibração. Dentro dos jogos, continuam dependendo do próprio jogo ou da Steam.

## Instalar

Baixe o `NovaLauncher-Instalador.exe` em [Releases](https://github.com/LucasArlen/NovaLauncher/releases) e abra. Não pede permissão de administrador. Ele não tem assinatura digital, então o SmartScreen do Windows pode avisar: **Mais informações → Executar assim mesmo**.

Depois, abra **Ajustes → Nova → Recomendações**: o Nova confere o que pode atrapalhar no seu PC, como a Steam também responder ao botão Xbox, e mostra onde mudar.

## Controles

| Função | Xbox | PlayStation |
|---|---|---|
| Jogar | A | ✕ |
| Voltar | B | ○ |
| Favoritar | X | □ |
| Buscar | Y | △ |
| Trocar de tela, aba ou grupo | LB / RB | L1 / R1 |
| Virar a página | LT / RT | L2 / R2 |
| Opções do jogo | ☰ | Options |
| Ajustes | ⧉ | Create (Share no PS4) |
| Menu rápido | Botão Xbox, ou ⧉ + ☰ juntos | Botão PS, ou Create + Options juntos |
| Pedir para o jogo fechar | Segurar ⧉ + ☰ por 2 s | Segurar Create + Options por 2 s |

A tela mostra os botões do controle em uso. Se ela errar, por exemplo com o DS4Windows, escolha em **Ajustes → Som e controle → Botões**.

No teclado: setas, Enter, Esc, F1 (menu rápido), F2 (Ajustes), F5 (atualizar a biblioteca), F11 (troca entre console e desktop) e Ctrl+F (pesquisar).

No modo desktop: botão direito na capa abre as opções, arrastar a capa até uma aba a coloca na coleção, e o botão Home do controle leva à Órbita.

## Jogos com launcher próprio

Alguns jogos abrem antes o REDlauncher, o Rockstar Games Launcher ou o Ubisoft Connect. O Nova espera; se o launcher ficar parado, aparece um aviso, e o **A** leva você até ele. Quando o jogo começa, ele assume a tela.

## O que já foi testado

O Nova nasceu e foi testado em um único PC (Windows 11, RTX 5070, controle de Xbox).

- **Com jogos de verdade:** Steam, Xbox e jogos adicionados à mão.
- **Só com dados simulados:** Epic Games, GOG, EA app, Ubisoft Connect, RPCS3, shadPS4, a passagem pelos launchers próprios e os controles de PlayStation.
- **Pode não funcionar:** o menu rápido sobre jogos em tela cheia exclusiva.

Se algo sair errado no seu, abra uma issue contando o jogo, a loja e o que apareceu.

## Privacidade

Não há conta, anúncio nem coleta de dados. O Nova só usa a internet para buscar capas, logos e fundos nas lojas da Steam e da Microsoft, no GameTDB e, se você quiser, no [SteamGridDB](https://www.steamgriddb.com), com a sua própria chave gratuita. Para isso, ele envia o nome ou o código do jogo. Favoritos, coleções e tempo de jogo ficam em `%APPDATA%\NovaLauncher`.

## Como compilar

Precisa do [SDK do .NET 10](https://dotnet.microsoft.com/download) e das ferramentas de C++ do Visual Studio.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

O programa sai na pasta `publicado`. Para gerar também o instalador, tenha o [Inno Setup 6](https://jrsoftware.org/isinfo.php) e acrescente `-Instalador`.

## Combina com

O [NovaHud](https://github.com/LucasArlen/NovaHud), overlay de desempenho. Com os dois no PC, o menu rápido usa as mesmas cores do overlay e, se você quiser, também o formato.

## Aviso

Projeto pessoal, sem vínculo com as lojas, os emuladores ou os estúdios citados. Nomes, capas e logos dos jogos pertencem aos seus donos.

## Licença

[MIT](LICENSE). Os projetos de código aberto que ele usa estão em [Licencas.txt](instalador/Licencas.txt).
