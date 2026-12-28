# Nova Orbit

Launcher de jogos para Windows que reúne a biblioteca de várias lojas em uma interface para controle. Tem modo console, em tela cheia, e modo desktop, em janela.

**[Baixar a versão mais recente](https://github.com/LucasArlen/NovaOrbit/releases/latest)** · Windows 10 e 11 · Gratuito

![Órbita no visual Cinema](docs/cinema.jpg)

## Funções

### Biblioteca
- Importação automática dos jogos instalados
- Jogos da Steam e da Epic ainda não instalados, com botão para instalar pela loja
- Jogos adicionados manualmente
- Coleções, favoritos, busca, filtros e jogos ocultos
- Tempo de jogo e última partida

### Durante o jogo
- Menu rápido pelo botão Xbox ou PS: volume, música, desempenho, fechar o jogo e suspender o PC
- Pausa do jogo com o menu aberto, configurável por jogo
- Interface fechada durante a partida; só um processo auxiliar continua ativo
- Nenhuma injeção de código nos jogos

### Troféus
- Progresso e lista dos troféus dos jogos da Steam
- Aviso na tela ao conquistar um troféu, com posição e tamanho configuráveis
- Leitura local, sem conta nem chave

### Música
- Faixa atual ao lado do relógio, no modo console
- Pausar, trocar de faixa e trocar de player pelo menu rápido
- Compatível com Spotify, YouTube no navegador e outros players que usam o painel de mídia do Windows

### Aparência
- Três visuais: Cinema, Planetas e Palco
- Capas, logos e fundos personalizáveis, com artes das lojas, do SteamGridDB ou do PC
- Ajuste da posição e do zoom da arte no visual Planetas
- Cor de destaque, fontes, sons e descanso de tela

### Outros
- Abertura de jogos com mods: exe, bat, cmd, ps1, atalho ou perfil do me3
- Navegação por volante
- Início com o Windows

## Capturas de tela

| Planetas | Palco |
|---|---|
| ![Planetas](docs/planetas.jpg) | ![Palco](docs/palco.jpg) |
| **Biblioteca** | **Ajustes** |
| ![Biblioteca](docs/biblioteca.jpg) | ![Ajustes](docs/ajustes.jpg) |
| **Troféus** | **Menu rápido** |
| ![Troféus](docs/trofeus.jpg) | ![Menu rápido](docs/musica.jpg) |
| **Posição da arte** | **Descanso de tela** |
| ![Posição da arte](docs/posicionar.jpg) | ![Descanso de tela](docs/descanso.jpg) |

## Compatibilidade

| Origem | Instalados | Não instalados | Testado com jogos reais |
|---|:---:|:---:|---|
| Steam | Sim | Sim | Sim |
| Xbox | Sim | Não | Sim |
| Epic Games | Sim | Sim | Só a lista da conta |
| GOG | Sim | Não | Não |
| EA app | Sim | Não | Não |
| Ubisoft Connect | Sim | Não | Não |
| RPCS3 e shadPS4 | Sim | Não | Não |
| Adicionados manualmente | Sim | Não | Sim |

As origens marcadas com "Não" foram testadas apenas com dados simulados, assim como os controles de PlayStation, os volantes e a abertura com mods. O desenvolvimento e os testes são feitos em um único PC (Windows 11, RTX 5070, controle de Xbox).

**Limitações conhecidas**
- O menu rápido pode não aparecer sobre jogos em tela cheia exclusiva.
- Controles de PlayStation funcionam sem vibração na interface.
- Pedidos de administrador do Windows só aceitam mouse ou teclado.

## Requisitos

- Windows 10 (1809 ou superior) ou Windows 11, 64 bits
- Controle de Xbox ou compatível, DualSense ou DualShock 4 (opcional)

## Instalação

1. Baixe o `NovaOrbit-Instalador.exe` em [Releases](https://github.com/LucasArlen/NovaOrbit/releases/latest).
2. Execute o instalador. Não é necessário ser administrador.
3. Se o SmartScreen aparecer, clique em **Mais informações → Executar assim mesmo**. O instalador não tem assinatura digital.
4. Em **Ajustes → Nova → Recomendações**, verifique as configurações do PC que podem interferir.

Para atualizar, execute o instalador novo. Dados e ajustes são mantidos.

## Controles

| Função | Xbox | PlayStation | Teclado |
|---|---|---|---|
| Jogar | A | ✕ | Enter |
| Voltar | B | ○ | Esc |
| Favoritar | X | □ | Ctrl+D |
| Buscar | Y | △ | Ctrl+F |
| Trocar de tela ou aba | LB / RB | L1 / R1 | Tab |
| Virar a página | LT / RT | L2 / R2 | Page Up / Page Down |
| Opções do jogo | ☰ | Options | Tecla de menu |
| Ajustes | ⧉ | Create ou Share | F2 |
| Posicionar a arte (Planetas) | R3 | R3 | F3 |
| Menu rápido | Botão Xbox, ou ⧉ + ☰ | Botão PS, ou Create + Options | F1 |
| Fechar o jogo | Segurar ⧉ + ☰ por 2 s | Segurar Create + Options por 2 s | |
| Atualizar a biblioteca | | | F5 |
| Alternar console e desktop | | | F11 |

Se os símbolos dos botões estiverem errados, altere em **Ajustes → Som e controle → Símbolos dos botões**.

## Privacidade

- Sem conta, anúncios ou coleta de dados.
- A internet é usada para buscar imagens na Steam, Microsoft, Epic, GameTDB e, opcionalmente, no [SteamGridDB](https://www.steamgriddb.com) com a chave do usuário. São enviados apenas o nome ou o código do jogo.
- Os dados ficam em `%APPDATA%\NovaOrbit`.

## Suporte

Problemas e sugestões: [Issues](https://github.com/LucasArlen/NovaOrbit/issues). Informe o jogo, a loja e a mensagem exibida.

## Projeto relacionado

[Nova Pulse](https://github.com/LucasArlen/NovaHud): overlay de desempenho. O menu rápido pode usar as cores e o formato dele.

## Licença

Uso gratuito, com [licença própria](LICENSE). Venda, redistribuição e modificação não são permitidas. O código publicado antes dela, inclusive com o nome NovaLauncher, continua sob a MIT. Componentes de terceiros: [Licencas.txt](instalador/Licencas.txt).

Projeto independente, sem vínculo com as lojas, os emuladores ou os estúdios citados. Nomes, capas e logos pertencem aos respectivos donos.
