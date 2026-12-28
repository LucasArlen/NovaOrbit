# Nova Orbit

Todos os seus jogos num lugar só, feito para usar do sofá, com o controle. Escuro, silencioso e com a arte de cada jogo no centro da tela.

![Órbita no visual Cinema](docs/cinema.jpg)

## O que ele faz

- **Junta a biblioteca** da Steam, Epic Games, GOG, EA app, Ubisoft Connect, Xbox, emuladores (RPCS3 e shadPS4) e bibliotecas externas já instaladas no PC. Os jogos da Steam e da Epic que não estão instalados também aparecem, prontos para instalar. O que faltar, você adiciona à mão.
- **Abre e volta sem passar pela área de trabalho.** A capa vira um eclipse enquanto o jogo carrega; ao fechar, você cai de volta no Nova.
- **Menu rápido dentro do jogo**, no botão Xbox (ou PS) ou apertando ⧉ e ☰ juntos: volume, desempenho, voltar para a Órbita, fechar o jogo ou suspender o PC. Fora do jogo, também troca entre console e desktop. Ele não injeta nada no jogo.
- **Mostra o que está tocando** no Spotify, no YouTube pelo navegador e em outros players que falem com o Windows: uma cápsula ao lado do relógio, no modo console, e pausar, trocar de faixa ou de player pelo menu rápido. Sem login.
- **Três visuais** (Cinema, Planetas e Palco), cor de destaque, fontes, sons, música, capas, logos e fundos trocáveis. A pasta de cada jogo abre pelas Opções.
- **Coleções, favoritos, busca e jogos ocultos.**
- **Troféus** dos jogos da Steam: quantos você já tem, a lista completa e um aviso no jogo quando você ganha um, sem conta nem chave. Quem conquista todos ganha o Eclipse Total, o prêmio do Nova.
- **Descanso de tela** no modo console: o eclipse no centro e os seus jogos em órbita. O tempo se escolhe em Ajustes → Aparência.
- **Modo desktop**, em janela, para quem está no teclado e mouse.
- **Leve com o jogo aberto:** a interface fecha, e só um acompanhante pequeno continua, para contar o tempo e ouvir o menu rápido.

| Planetas | Palco |
|---|---|
| ![Planetas](docs/planetas.jpg) | ![Palco](docs/palco.jpg) |
| **Biblioteca** | **Ajustes** |
| ![Biblioteca](docs/biblioteca.jpg) | ![Ajustes](docs/ajustes.jpg) |
| **Troféus** | **Descanso de tela** |
| ![Troféus](docs/trofeus.jpg) | ![Descanso de tela](docs/descanso.jpg) |
| **Música no menu rápido** | **Abrindo um jogo** |
| ![Música no menu rápido](docs/musica.jpg) | ![Abrindo um jogo](docs/abrindo.jpg) |

## Requisitos

- Windows 10 (1809 ou mais novo) ou 11, de 64 bits. Não precisa instalar mais nada.
- Controle de Xbox (ou compatível), DualSense ou DualShock 4, por cabo ou Bluetooth. Teclado e mouse também funcionam.
- Os de PlayStation são lidos direto pelo Nova, sem programa extra, mas ainda sem vibração. Dentro dos jogos, continuam dependendo do próprio jogo ou da Steam.
- Mods: em **Opções → Como abrir**, escolha o arquivo que inicia o jogo com eles (exe, bat, cmd, ps1, atalho ou perfil do me3). O Nova usa sempre o mesmo ou pergunta ao jogar.
- Volantes também navegam. O Logitech G29 e o G923 de PlayStation já vêm configurados; os outros você ensina uma vez em Ajustes, Som e controle.

## Instalar

Baixe o `NovaOrbit-Instalador.exe` em [Releases](https://github.com/LucasArlen/NovaOrbit/releases) e abra. Não pede permissão de administrador. Ele não tem assinatura digital, então o SmartScreen do Windows pode avisar: **Mais informações → Executar assim mesmo**.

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

A tela mostra os botões do controle em uso. Se ela errar, por exemplo com o DS4Windows, escolha em **Ajustes → Som e controle → Símbolos dos botões**.

Quando o Windows pede permissão de administrador, responda com o mouse ou o teclado: essa tela é isolada, e o Nova não tem como levar o controle até ela.

No volante, o direcional ou o giro passam os jogos, e as borboletas trocam de tela. Durante uma partida ele é só do jogo: para o menu rápido, use um controle.

Com o menu rápido aberto, o jogo fica pausado. Para um jogo online, que não deve parar, escolha **Não pausar com o menu aberto** nas Opções dele.

Ao abrir um jogo com outro ainda aberto, o Nova pergunta se deve fechar o anterior ou deixar os dois. Dá para fixar a resposta em **Ajustes → Nova → Ao abrir outro jogo**. Fechar pode fazer você perder o progresso que não foi salvo.

Com algo tocando, o menu rápido ganha o item Música: A pausa, ▲ ▼ trocam a faixa e X troca de player quando há mais de um aberto.

No teclado: setas, Enter, Esc, F1 (menu rápido), F2 (Ajustes), F5 (atualizar a biblioteca), F11 (troca entre console e desktop) e Ctrl+F (pesquisar).

No modo desktop: botão direito na capa abre as opções, arrastar a capa até uma aba a coloca na coleção, e o botão Home do controle leva à Órbita.

## Jogos com launcher próprio

Alguns jogos abrem antes o REDlauncher, o Rockstar Games Launcher ou o Ubisoft Connect. O Nova espera; se o launcher ficar parado, aparece um aviso, e o **A** leva você até ele. Quando o jogo começa, ele assume a tela.

## O que já foi testado

O Nova nasceu e foi testado em um único PC (Windows 11, RTX 5070, controle de Xbox).

- **Com jogos de verdade:** Steam, Xbox e jogos adicionados à mão. A música, com o Spotify e com o YouTube no Opera.
- **Só com dados simulados:** abrir e instalar jogos da Epic Games (a lista da conta foi conferida com uma biblioteca de verdade), GOG, EA app, Ubisoft Connect, RPCS3, shadPS4, jogos abertos com mods, a passagem pelos launchers próprios, os controles de PlayStation e os volantes.
- **Pode não funcionar:** o menu rápido sobre jogos em tela cheia exclusiva.

Se algo sair errado no seu, abra uma issue contando o jogo, a loja e o que apareceu.

## Privacidade

Não há conta, anúncio nem coleta de dados. O Nova só usa a internet para buscar capas, logos e fundos nas lojas da Steam, da Microsoft e da Epic, os desenhos dos troféus na Steam, capas no GameTDB e, se você quiser, no [SteamGridDB](https://www.steamgriddb.com), com a sua própria chave gratuita. Para isso, ele envia o nome ou o código do jogo. O que está tocando é lido do próprio Windows e não sai do PC. Favoritos, coleções e tempo de jogo ficam em `%APPDATA%\NovaOrbit`.

