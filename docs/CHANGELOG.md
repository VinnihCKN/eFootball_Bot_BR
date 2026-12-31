# Histórico de mudanças

## 31/12/2026 — 1.101

- Eventos que pedem uma seleção (ex.: Legend: Elite Nations): o bot escolhe o Brasil. Se ele não estiver na lista, escolhe a França; se nenhuma das duas aparecer, fica com a primeira. Antes ficava sempre com a primeira da lista, a Noruega.

## 31/12/2026 — 1.100

- Desafio temático com nível fixo: depois de 3 partidas sem vitória na conta, o bot deixa o evento pendente e segue para os outros eventos e contas. A conta não recebe o check de "eventos feitos" e tenta de novo na próxima vez que o bot for ativado. Antes ele repetia o desafio sem limite.

## 31/12/2026 — 1.99

- Desafio temático de seleções (Legend: Elite Nations): o bot passa pelas telas "Escolha uma região" e "Escolha uma Categoria" e joga com a primeira seleção da lista. Antes ele voltava e desistia da conta.
- Nesse evento o nível é fixo (Superastro no desafio 1), então depois de uma derrota o bot repete o desafio no mesmo nível.

## 29/12/2026 — 1.97

- Pegar habilidades: se o jogador recém-contratado não for o primeiro da lista Jogadores, o bot abre Ação (X, o quadrado no controle do PlayStation) e coloca a lista em ordem de contratação. Se ele ainda não aparecer em primeiro, inverte a ordem com o Y. Antes o bot parava ali, sem treinar ninguém.
- A conferência do nome continua: o bot só treina o jogador que acabou de contratar.

## 28/12/2026 — 1.96

- O programa agora se chama **Efootball Bot BR**, com escudo novo, e o arquivo é `Efootball Bot BR.exe`. Se o `eFootball Bot.exe` antigo ainda estiver na pasta, ele é atualizado junto, para os atalhos antigos continuarem funcionando.
- Painel do PC reorganizado: tarefas por conta e execução em cartões separados, seletor do nível da turnê no tema do painel e botão **Ampliar** na Atividade da sessão, que abre o histórico numa janela maior.
- Aba Contas: clique em qualquer parte da conta para marcar ou desmarcar. A lista não volta mais para o começo quando atualiza.
- Página do celular refeita, com as abas Painel e Contas, prévia do jogo ao vivo e a opção **Evento em segundo plano** (antes "Mini tela").

## 28/12/2026 — 1.95

- **Pegar habilidades** agora sempre vem desmarcada quando o bot abre. Antes o bot lembrava a última escolha e podia abrir com ela marcada.

## 28/12/2026 — 1.94

- Pegar habilidades: se depois de ordenar por Preço o primeiro da lista ainda for um jogador caro, o bot volta em Ordenar e inverte a ordem com o Y, para o mais barato vir primeiro. Antes ele desistia na primeira tentativa.

## 28/12/2026 — 1.93

- Pegar habilidades: acha a opção Preço em Ordenar também nos PCs em que o Windows não lia essa palavra curta.
- Pegar habilidades: lê a quantidade de fichas quando ela tem um algarismo só. Se mesmo assim não conseguir ler, mas vir que não é 0, continua usando as fichas em vez de parar.

## 28/12/2026 — 1.92

- Pegar habilidades: tenta por mais tempo ler quantas fichas aleatórias a conta tem. Se mesmo assim não conseguir, guarda uma captura da tela na pasta `logs` para o erro ser corrigido.

## 28/12/2026 — 1.91

- Pegar habilidades: quando o jogo mostra uma explicação na primeira visita a uma tela (por exemplo, "Contrate um Jogador Normal"), o bot aperta Continuar em cada passo até o fim e segue pegando as habilidades. Antes ele tentava voltar, a explicação não fechava e a conta parava ali.

## 28/12/2026 — 1.90

- Ao abrir, aparece na hora uma janelinha "Abrindo o eFootball Bot" com barra em movimento, até o painel surgir. Ela também fica na tela enquanto uma versão nova é baixada e instalada.
- Clicar de novo enquanto ele está abrindo não abre um segundo bot.

## 28/12/2026 — 1.89

- **Login diário**, **Evento semanal** e **Pegar habilidades** agora são independentes. Com só uma marcada, o bot entra em cada conta marcada, faz só aquela tarefa e passa para a próxima. Com as três, a ordem em cada conta é login, eventos, habilidades. Antes, sem o Login diário, o bot não trocava de conta e só usava o jogo já aberto.
- Só com Pegar habilidades marcado, o bot entra nas contas toda vez que você ativar, mesmo que já tenha conferido as fichas no dia.
- Sem Login diário, o bot não faz o Jogo diário, não recolhe prêmios, não gira boxes e não marca a conta como coletada.

## 28/12/2026 — 1.88

- O painel mostra qual conta está em coleta, em Etapa atual e no título da janela (por exemplo, "1/3 • nome da conta").

## 28/12/2026 — 1.87

- Nova chave **Pegar habilidades**, logo abaixo de Evento semanal, no painel e no celular. Com ela marcada, cada conta faz o login, os eventos e depois usa as fichas de habilidade aleatória até acabarem. Também funciona sozinha, com o jogo aberto, e fica guardada para a próxima vez.
- A conta com login e eventos já feitos é aberta de novo se as fichas dela ainda não foram conferidas no dia.

## 28/12/2026 — 1.86

- Tela desconhecida: o bot tenta sair sozinho antes de reabrir o jogo. Aperta OK só em aviso que tem apenas esse botão e não fala em gastar, contratar ou jogar; nos outros casos usa Voltar. Telas de termos, senha e idade ficam para você.
- Prêmios: fecha o aviso "Impossível pegar item", que travava a conta, e avisa no Telegram que há item para escolher.

## 28/12/2026 — 1.85

- Prêmios: reconhece o aviso "Recebeu tudo" quando ele diz "Alguns itens não foram obtidos". Antes a conta travava nessa tela. O item que sobra na caixa fica para você escolher, e o bot avisa no Telegram.

## 28/12/2026 — 1.84

- Novo botão **Pegar habilidades**: contrata em Jogador Normal um jogador de preço 0 (nunca goleiro), coloca nele uma habilidade aleatória e repete com um jogador novo até zerar as fichas. Não gasta GP nem a ficha de habilidade selecionada.
- Pode ser ativado de qualquer menu do jogo: o bot acha o caminho de volta ao menu inicial. Com uma partida em andamento, ele avisa e não mexe.
- Avisa no Telegram qual jogador pegou qual habilidade e quantas fichas restam. Sem nenhuma ficha, avisa que não tem habilidade disponível.

## 27/12/2026 — 1.83

- Contratos: fecha o aviso "Contrato selecionado Expira em breve", que travava o bot por 10 minutos e impedia as boxes grátis. O vencimento também vai para o registro e o Telegram. O contrato continua guardado para você escolher.

## 27/12/2026 — 1.82

- Tudo pelo controle virtual: a abertura do jogo, a tela inicial, os avisos e o menu do Jogo diário também deixaram o teclado, que o jogo às vezes ignorava. O teclado só é usado se o ViGEmBus não estiver instalado.

## 27/12/2026 — 1.81

- No menu, o bot percebe em poucos segundos que as setas do teclado não andam e passa para o controle virtual. Na 1.80 levava quase 1 minuto.

## 27/12/2026 — 1.80

- Quando o jogo deixa de responder ao teclado, o bot percebe depois de 3 toques sem efeito e passa a usar o controle virtual até o jogo ser reaberto. Vale para a tela inicial, os avisos da abertura e o Jogo diário. Antes ele ficava parado na tela inicial.

## 27/12/2026 — 1.79

- Jogo diário: quando um aviso com OK não fecha com o teclado (visto em "Prêmio do trajeto"), o bot aperta o A do controle. Se continuar preso, reabre o jogo na mesma conta em vez de seguir com a tela travada.
- Contratos: se ficar 3 minutos na mesma etapa, para ali, guarda uma captura e registra onde parou. Antes esperava 10 minutos sem deixar pista.

## 25/12/2026 — 1.78

- Pasta do bot organizada: na principal ficam só o `eFootball Bot.exe`, o `compilar.cmd`, o `iniciar.cmd` e o `README.md`. O resto foi para `codigo`, `imagens`, `bibliotecas`, `dados`, `logs`, `docs` e `testes`.
- Os arquivos deste PC (contas, coletas, eventos, níveis e Telegram) vão sozinhos para a pasta `dados`, e o registro vai para `logs`. Nada é apagado.

## 24/12/2026 — 1.77

- Conta Xbox: depois de fechar o jogo para ativar o Modo janela, o Windows às vezes avisa "Este jogo já está em execução". O bot fecha esse aviso e tenta de novo, em vez de desistir da conta.

## 24/12/2026 — 1.76

- Desafio temático: quando o nível certo já está marcado na lista, o bot volta em vez de insistir no botão de confirmar.
- O nível já rebaixado fica guardado por conta: se o bot for reaberto no meio do evento, continua nele em vez de voltar para Lenda.

## 24/12/2026 — 1.75

- Desafio temático: depois da derrota, sai do painel do evento e volta à lista para jogar o desafio de novo no nível mais baixo.

## 24/12/2026 — 1.74

- Desafio temático: reconhece o aviso "Falha ao concluir o desafio", que aparece depois de uma derrota (inclusive nos pênaltis). O bot confirma e joga de novo um nível abaixo, mesmo se tiver sido religado no meio da partida.

## 24/12/2026 — 1.73

- Reconhece o ✓ de evento concluído também em cartão com moldura (ex.: natalina). Antes o bot parava na lista e não chegava a recolher os prêmios nem a girar as boxes grátis.
- Tela desconhecida com o botão Voltar não é mais confundida com a pausa: o bot registra a captura e reinicia o jogo depois de 3 minutos, em vez de esperar calado.

## 24/12/2026 — 1.72

- Desafio temático: confirma os avisos de adversário e de jogadores emprestados, confere os controles automáticos e troca o nível pela Config. do evento.

## 24/12/2026 — 1.71

- Desafio temático: confirma o aviso "Selecionar Lenda?" (ou Craque, ou Normal) antes da partida.

## 24/12/2026 — 1.70

- Desafio temático: o bot começa em Lenda, que dá o prêmio maior. Se a partida terminar sem vitória, desce para Craque e depois para Normal, até concluir o evento. Só vale para esse tipo de evento.
- O evento temático não é mais pulado.

## 24/12/2026 — 1.69

- Depois da partida, o bot confirma o aviso "Prêmio da promoção" da campanha de fim de ano e segue para a próxima.

## 24/12/2026 — 1.68

- Evento de desafio temático: o bot escolhe o clube em destaque e reconhece a lista de três níveis (Normal, Craque e Lenda).
- Só um dos níveis dá prêmio. Enquanto o nível não for escolhido, o bot pula esse evento, joga os outros e não marca a semana como feita.

## 24/12/2026 — 1.67

- Capa do evento: o bot acha os botões Entrar e Detalhes mesmo quando ficam mais acima ou mais abaixo, como no evento de desafio temático novo.

## 24/12/2026 — 1.66

- Depois da atualização do jogo, o cartão Eventos passou a ser o primeiro da tela Partida e o bot ficava parado ali. Agora ele reconhece o cartão nessa posição.
- O reconhecimento olha a palavra "Eventos" e a borda do foco, não a imagem da capa, que muda toda semana.

## 23/12/2026 — 1.64

- Aviso para deixar o controle físico (PS5, Xbox) desligado, porque ele entra em conflito com o bot. Aparece antes de ativar, nos primeiros 30 segundos depois de ativar e na página do celular.

## 23/12/2026 — 1.63

- Ao abrir, o bot confere se o ViGEmBus (controle virtual) está instalado e mostra a situação no alto do painel.
- Se faltar, avisa que não consegue jogar sem ele e oferece instalar pela fonte oficial. A instalação só começa se você aceitar.

## 23/12/2026 — 1.61

- A versão agora aparece no formato 1.61, no programa, na página do celular e neste histórico.

## 23/12/2026 — 1.60

- Página do celular e do navegador: a logo do topo não aparece mais esticada.

## 23/12/2026 — 1.59

- As atualizações agora vêm do GitHub. Vale para a abertura do bot, o botão Atualizar bot e a versão mostrada na tela.

## 22/12/2026 — 1.58

- Boxes grátis: o bot espera o aviso vermelho de Contratos aparecer antes de concluir que não há box. Antes olhava uma vez só e podia pular a conta em silêncio.
- O aviso de jogador bom vale também para os prêmios (conferido com a captura do Rúben Dias, 94). O nome de cada prêmio fica no registro.
- Primeiro Campo: a imagem do último placar visto fica guardada em `logs`. Ainda não foi visto em uma partida.

## 22/12/2026 — 1.56

- Logo nova: uma bola-robô amarela em fundo azul, no ícone, no programa e no painel do celular.
- Barra de título própria, nas cores do programa, com botões novos de minimizar e fechar.
- Conferido com a janela aberta: minimizar, restaurar e fechar funcionam. Arrastar a janela ainda não foi testado.

## 22/12/2026 — 1.55

- Resumo por conta no fim da fila: eventos, GP, moedas, vitórias no Primeiro Campo, boxes, jogadores bons e contratos selecionados para escolher. Vai em uma mensagem só no Telegram, e a lista completa fica em `resumo.txt`.
- Aviso na hora, com foto, quando a box grátis traz um jogador de nota 90 ou mais ou uma carta especial.
- A leitura foi conferida com 15 capturas de jogadores reais. Ainda falta ver o aviso e o resumo em uma fila completa.

## 22/12/2026 — 1.54

### Recompensas

- Recolhe tudo da caixa de entrada e das Missões e informa quanto entrou de GP e de moedas.
- Joga partidas extras de turnê para liberar os prêmios da Central da Campanha.
- Confirma sozinho o aviso "Fulano entrou no seu time".

### Primeiro Campo

- Modo novo: o bot joga contra a IA, confere as vitórias e recolhe os prêmios. Se o próximo adversário ainda estiver trancado, volta ao menu.
- Conduz mais a bola, chuta com menos força e não usa carrinho na defesa.
- Avisa quando há jogador suspenso ou lesionado no plano de jogo.

### Boxes grátis

- Gira as boxes aleatórias pagas com contrato grátis. Não usa moedas, GP, contrato selecionado nem contrato direto.
- Testado em 22/12: 14 boxes seguidas em uma conta, com saída sozinho dos Contratos.

### Correções

- O cartão "Para iniciantes" não impede mais a entrada em Eventos. Ele é reconhecido pela etiqueta verde e pela borda, sem depender do nome.
- Avisa quando outra janela prende a tela e traz de volta o jogo que ficou fora do monitor (ainda não vistos em uso real).
- As 68 capturas de teste mantiveram a classificação esperada.

## 20/12/2026 — 1.48

- Tema Champions Gold no aplicativo e no painel pelo navegador.
- Estádio animado e transição para a transmissão em mini tela.
- Os arquivos do bot agora ficam na raiz. Para instalações antigas, veja a seção de atualização em LEIA-ME.md.

## 15/12/2026 — V1 beta

### Painel renovado

A prévia agora mostra um campo ilustrado enquanto não há transmissão. Durante o evento em mini tela, a imagem do jogo ocupa esse espaço. O painel destaca o tempo ativo, separa os contadores e mostra como iniciar a tarefa selecionada. A aba Contas também ganhou o novo acabamento.

Para carregar a nova interface, aguarde o fim da sessão, feche o bot e abra `iniciar.cmd`. A atualização preserva as contas e os registros locais.

A compilação passou e as 19 capturas de teste mantiveram a mesma classificação, inclusive o aviso de partida abandonada.

### Login após interrupção de partida

Ao reabrir o jogo, o bot agora reconhece o aviso “Partida anterior abandonada” pelo título e pela mensagem de derrota. Mesmo quando a leitura de texto não detecta o botão OK, o bot confirma o aviso e continua o login.

O teste no jogo confirmou que o aviso foi fechado e o login terminou. As outras 18 capturas de teste mantiveram a classificação anterior.

