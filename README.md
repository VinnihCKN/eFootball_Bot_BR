# Efootball Bot BR

Programa para Windows que faz as tarefas repetitivas do eFootball no PC: entra em cada conta, coleta os prêmios do dia, joga os eventos semanais **contra a IA** e manda um resumo no Telegram.

Ele funciona olhando a tela do jogo e apertando botões, como uma pessoa faria. Não altera arquivos do jogo nem lê a memória dele.

> **Aviso.** Projeto pessoal, sem vínculo com a Konami. Os [Termos de Uso do eFootball](https://legal.konami.com/games/efootball/terms/tou/202607/pt-br.html) proíbem software de automatização e bots, e a Konami [suspende contas por isso](https://www.konami.com/efootball/pt-br/topic/news/5907). Quem usa assume o risco de perder a conta. O bot não joga partidas contra outras pessoas (PvP).

![Painel do bot com a prévia do campo, os contadores e os controles](docs/prints/01-painel.png)

## Funciona com contas Steam e Xbox

O bot farma nas duas versões do jogo para PC, e as contas das duas podem ficar na mesma fila. A coleta e os eventos são os mesmos. O que muda é a troca de conta:

| | Steam | Xbox |
|---|---|---|
| **Quantas contas por fila** | Todas as que a Steam lembra a senha neste PC | Uma: a que está conectada no Xbox do Windows |
| **Troca de conta** | O bot fecha e reabre a Steam na próxima conta | O bot não troca. Para usar outra, entre nela e ative o bot de novo |
| **Ordem na fila** | Primeiro | Por último |

## Dá para controlar pelo celular ou por outro PC

Com o bot aberto, você acompanha e controla tudo pelo navegador de qualquer aparelho na mesma rede local, sem instalar nada nele. Dá para ver a tela do jogo, ativar e desativar o bot, escolher as contas e trocar os níveis. Veja [como acessar](#pelo-celular-ou-por-outro-pc).

## Resumo: o que cada opção faz

| Opção | O que faz | Quando repete |
|---|---|---|
| **Login diário** | Entra em cada conta marcada, pega o bônus de login, faz o Jogo diário, recolhe os prêmios e gira as boxes grátis | Uma vez por dia. O dia do jogo vira às 23h |
| **Evento semanal** | Joga os eventos contra a IA até terminar a lista | Eventos novos no domingo às 23h e na quinta às 8h |
| **Pegar habilidades** | Entra em cada conta marcada e usa as fichas de habilidade aleatória até acabarem | Sozinha, toda vez que você ativar. Com as outras, uma vez por dia |
| **Login diário + Evento semanal** | Além das duas tarefas, joga partidas extras da campanha e o Primeiro Campo | Cada parte segue o seu horário |
| **Evento em segundo plano** | Durante os eventos, o jogo roda fora do monitor e sem som, com a imagem no painel | Enquanto o evento estiver rodando |
| **Desligar o PC ao concluir** | Desliga o PC no fim, com 60 segundos para cancelar | Sempre abre desmarcado |

Login diário, Evento semanal e Pegar habilidades são independentes: marque uma, duas ou as três. Em cada conta, o bot faz só o que estiver marcado, nesta ordem: login, eventos, habilidades. O bônus de login aparece sozinho quando o jogo abre, então ele é recebido em qualquer opção. O Jogo diário, os prêmios e as boxes só são feitos com *Login diário* marcado.

Os horários são os do Brasil (Brasília) e estão fixos no código.

## Coleta: o que acontece em cada conta

A fila começa pela conta Steam que já está conectada, passa pelas outras da Steam e termina na do Xbox. Em cada conta, o bot segue esta ordem:

1. **Confere se falta algo.** Se as tarefas marcadas já foram feitas, pula a conta. Só com *Pegar habilidades* marcado, entra sempre.
2. **Troca de conta.** Na Steam, fecha e reabre o programa na conta certa. Só funciona com contas em que a Steam lembra a senha. O bot não pede nem guarda senhas. No Xbox, só confere se a conta conectada é a esperada.
3. **Abre o jogo** em janela de 1280 × 720. Se abrir em outro tamanho, ajusta no configurador do jogo.
4. **Passa pela abertura e pega o bônus de login.** Fecha notícias, avisos e ofertas. Não aceita termos de uso nem confirma compras: nesses casos, espera por você.
5. **Faz o Jogo diário**, se o ícone tiver a bolinha vermelha. Só com *Login diário* marcado.
6. **Recolhe os prêmios** da caixa de entrada e das Missões. Só com *Login diário* marcado.
7. **Joga os eventos**, se *Evento semanal* estiver marcado e a lista ainda não foi concluída. Com *Login diário* marcado, recolhe os prêmios de novo.
8. **Joga partidas extras** da Central da Campanha, até 3 por conta em cada rodada, e recolhe o que liberou. Só com *Login diário* e *Evento semanal* marcados.
9. **Joga o Primeiro Campo**, se houver adversário liberado. Só com *Login diário* e *Evento semanal* marcados.
10. **Gira as boxes grátis** em Contratos. Só com *Login diário* marcado.
11. **Pega as habilidades**, se *Pegar habilidades* estiver marcado.
12. **Fecha o jogo** e vai para a próxima conta.

Se uma conta der erro, o bot registra, fecha o jogo e segue para a próxima.

### Bônus de login

É o prêmio que o jogo entrega ao entrar no dia. O bot confirma o aviso e marca a conta com "✓ Coletado hoje".

![Tela de bônus de login do jogo](testes/abertura/bonus-login.png)

### Jogo diário

O bot só entra quando o ícone tem a bolinha vermelha, que indica que o jogo do dia ainda não foi feito.

![Menu do jogo com a notificação no ícone Jogo diário](testes/abertura/diario-notificacao.png)

Ele bate o pênalti com um controle virtual, sorteando esquerda, meio ou direita, avança no tabuleiro e volta ao menu.

![Pênalti do Jogo diário](testes/abertura/penalti.png)

### Prêmios

Na caixa de entrada, o bot aperta "Receber tudo" e tenta ler quanto entrou de GP e de moedas. Nas Missões, abre cada cartão e recebe o que estiver liberado.

![Caixa de entrada com prêmios para receber](docs/prints/caixa-de-entrada.png)

![Cartões da tela Missões](docs/prints/missoes.png)

### Boxes grátis

Em Contratos, o bot gira somente as boxes pagas com **contrato aleatório**, até 30 por conta em cada rodada. Antes de confirmar, ele lê a tela de pagamento. Se aparecer moeda, GP, contrato selecionado ou contrato direto, volta sem confirmar.

### Habilidades

A chave **Pegar habilidades** usa as fichas de habilidade aleatória de cada conta marcada até acabarem. Ela sempre vem desmarcada quando o bot abre. Sozinha, o bot entra na conta só para isso. Com as outras tarefas, é a última. O botão de mesmo nome faz o mesmo na hora, na conta que está aberta. Para cada ficha, o bot contrata um jogador normal de preço 0 que não seja goleiro, faz o Treino de habilidade nele e avisa no Telegram o que saiu. Ele para quando as fichas acabam. Só confirma a contratação se o preço na tela for 0.

Quando vem um jogador de nota 90 ou mais, ou uma carta especial, ele avisa na hora pelo Telegram.

> Falta um print desta tela.

## Eventos: como o bot joga

O bot vai em **Partida → Eventos → Contra a IA** e percorre os cartões da esquerda para a direita. Os que já têm ✓ são pulados. Quando todos estão feitos, a conta recebe a marca "✓ Eventos" até a próxima troca de eventos.

Nos eventos, **quem controla o time é o próprio jogo**. O bot liga o *Controle automático*, começa a partida, pula apresentações e replays, passa pelo intervalo e pelo resultado e começa a próxima.

### Evento de turnê

Cada partida dá pontos, e os pontos liberam prêmios.

![Capa de um evento de turnê](testes/232952-desconhecido.png)

Antes de jogar, o bot confere o nível da partida e liga os dois controles automáticos. O nível padrão é **Lenda**, que rende mais pontos, e pode ser trocado no painel.

![Configuração do evento com nível Lenda e controles automáticos ligados](testes/235620-desconhecido.png)

O evento termina quando o prêmio principal já foi obtido e o próximo prêmio é o de 100 GP, que o jogo repete quando não há mais itens. Se ainda houver outros prêmios depois do principal, o bot continua.

![Evento de turnê com o prêmio principal obtido](testes/hub-premio-obtido.png)

### Evento de desafio

É uma lista de desafios de vitória. O bot abre o primeiro pendente, escolhe o nível e joga até todos terem ✓. O nível padrão é **Profissional** e só pode ser trocado pelo painel do navegador.

No desafio temático só existem Normal, Craque e Lenda. O bot começa em Lenda e desce um nível a cada partida sem vitória.

Quando o evento pede uma seleção, o bot escolhe o Brasil ou, se ele não estiver na lista, a França.

Quando o evento tem nível fixo (ex.: Legend: Elite Nations, que pede uma seleção), não há como descer: depois de 3 partidas sem vitória na conta, o bot deixa esse evento pendente, segue para os outros e tenta de novo na próxima vez que você ativar.

> Falta um print desta tela.

### Partidas extras da campanha

Em algumas campanhas, cada partida avança um espaço e libera um prêmio. O bot conta quantos espaços estão liberados e repete um evento de turnê para avançar.

### Primeiro Campo

É um modo para contas iniciantes: novos adversários abrem a cada dia, e cada vitória dá um jogador. Com 11 vitórias, vem o prêmio final.

![Tela do Primeiro Campo com os adversários por dia](docs/prints/primeiro-campo.png)

Este é o único modo em que **o próprio bot joga**, porque aqui o jogo não oferece controle automático. Ele lê o radar, a miniatura do campo na parte de baixo da tela, para achar a bola e os jogadores, e decide se conduz, passa, chuta ou marca. São no máximo 3 partidas por conta em cada rodada.

### O que o bot não joga

- Partidas contra outras pessoas (PvP).
- Torneios.
- Eventos que peçam algo diferente de turnê ou desafio de vitória. Eles exigem que você jogue.

## O painel

- **Painel:** mostra a etapa atual, a prévia do jogo, as partidas, os replays pulados, os comandos enviados e o tempo ativo. É onde você marca as opções e clica em **Ativar bot**.
- **Contas:** lista as contas encontradas na Steam e no Xbox deste PC, com o que já foi feito em cada uma. Marque as que entram na fila.
- **Resetar eventos** (na aba Contas): apaga a marca "✓ Eventos" de todas as contas, para o bot procurar eventos de novo.
- **Atualizar bot:** procura uma versão nova no GitHub, baixa, compila e reabre.

![Aba Contas com três contas de exemplo e as marcas de coleta e eventos feitos](docs/prints/02-contas.png)

*Os prints do programa são da versão 1.64, com contas e marcas de exemplo.*

Com *Desligar o PC ao concluir* marcado, este aviso aparece no fim:

![Aviso com contagem de 60 segundos e botão Cancelar](docs/prints/03-aviso-desligar.png)

### Pelo celular ou por outro PC

1. Deixe o bot aberto no PC do jogo.
2. Conecte o celular ou o outro PC na mesma rede (Wi-Fi ou cabo).
3. Veja o endereço no painel do bot, em **Atividade da sessão**, na linha que começa com `REMOTO`. Ele tem o formato `IP-DO-PC:8777`.
4. Abra `http://IP-DO-PC:8777` no navegador. No próprio PC do jogo, use `http://localhost:8777`.

Se a página não abrir, confira se o Firewall do Windows permite o Efootball Bot BR na rede privada. Fora de casa, dá para acessar pelo Tailscale, instalado nos dois aparelhos.

**A página não tem senha.** Ela só responde ao próprio PC, à rede local e ao Tailscale, e qualquer pessoa nessas redes pode controlar o bot. Não abra essa porta no roteador.

No PC:

![Página do bot aberta no navegador do PC](docs/prints/04-pagina-pc.png)

No celular:

<img src="docs/prints/05-pagina-celular.png" alt="Página do bot aberta no celular" width="360">

### Avisos no Telegram (opcional)

O bot avisa sobre partidas, com foto do resultado, eventos concluídos, prêmios, jogadores bons, erros e o resumo da fila.

1. Crie um bot com o `@BotFather` no Telegram e copie o token.
2. Crie o arquivo `telegram.txt` dentro da pasta `dados`, com o token na primeira linha.
3. Mande `/start` para o seu bot no Telegram.
4. Teste com `"Efootball Bot BR.exe" telegram`.

O token funciona como uma senha. Não publique esse arquivo.

## Quando algo dá errado

- **Conexão perdida:** o bot fecha o jogo e tenta de novo na mesma conta, até 2 vezes.
- **Parado na mesma tela por 3 minutos nos eventos:** trata como travamento e reinicia o jogo da mesma forma. Fora da fila de contas, só para e avisa.
- **Tela desconhecida:** guarda uma captura na pasta `logs` para ser estudada depois.
- **Outra janela na frente do jogo:** tenta trazer o jogo de volta e avisa pelo Telegram qual janela está atrapalhando.

![Aviso de conexão perdida](testes/conexao-perdida.png)

## Instalar

Não há programa pronto para baixar. O bot é compilado no seu PC, com o compilador que já vem no Windows.

Você precisa de:

- Windows de 64 bits, com o reconhecimento de texto (OCR) em português.
- eFootball em português do Brasil, pela Steam ou pelo Xbox.
- Git: `winget install --id Git.Git -e`
- ViGEmBus, o controle virtual que o bot usa para jogar. Se faltar, o próprio bot avisa ao abrir e oferece instalar.

Depois:

1. Baixe o código: `git clone https://github.com/VinnihCKN/eFootball_Bot_BR.git`
2. Abra `iniciar.cmd`. Na primeira vez, ele compila e abre o bot.
3. Na aba **Contas**, marque as contas. Todas que entram sozinhas já vêm marcadas.
4. Feche o jogo e desligue o seu controle, se houver um ligado no PC.
5. Escolha as opções no **Painel** e clique em **Ativar bot**.

### O controle virtual ViGEmBus

Sempre que abre, o bot confere se o ViGEmBus está instalado e mostra o resultado no alto do painel, à direita:

- **✓ ViGEmBus instalado:** está tudo certo.
- **ViGEmBus não instalado • clique para instalar:** o bot abre um aviso com os botões *Instalar agora* e *Agora não*. A instalação só começa se você clicar, e o Windows pede sua permissão.
- **ViGEmBus não respondeu:** reinicie o PC se o bot não conseguir jogar.

![Aviso O bot precisa do ViGEmBus, com os botões Instalar agora e Agora não](docs/prints/06-aviso-vigembus.png)

O pacote é o oficial, baixado pelo winget, o instalador do Windows. Se o winget faltar ou a instalação falhar, o aviso oferece a [página oficial](https://github.com/nefarius/ViGEmBus/releases/latest). Para instalar antes de abrir o bot: `winget install --id ViGEm.ViGEmBus -e`.

### Deixe o seu controle desligado

Um controle de verdade ligado no PC, como o do PS5 ou do Xbox, entra em conflito com o controle virtual do bot. Desligue o seu antes de ativar.

O bot lembra disso no painel e na página do celular, mas não detecta se há um controle ligado.

### Só os eventos ou só as habilidades

Deixe marcada só a tarefa que você quer e ative. O bot abre o jogo em cada conta marcada, faz só ela e passa para a próxima. Se nenhuma conta estiver marcada, ele usa o jogo que já estiver aberto em janela de 1280 × 720.

### Usar o PC enquanto o bot trabalha

Durante a coleta, deixe o PC livre: o jogo precisa ficar na frente. Durante os eventos, com o *Evento em segundo plano* ligado, dá para usar o PC.

### Compilar sem atualizar

O `compilar.cmd` compila sem procurar atualizações. No fim, ele testa se o bot ainda reconhece as telas da pasta `testes`.

## O que há na pasta

| Item | Para que serve |
|---|---|
| `Efootball Bot BR.exe` | O bot. Aparece depois da primeira compilação |
| `iniciar.cmd` | Procura atualização, compila se precisar e abre o bot |
| `compilar.cmd` | Só compila |
| `dados` | Contas marcadas, coletas, eventos, níveis e Telegram deste PC |
| `logs` | Registro e capturas de tela |
| `imagens`, `codigo`, `bibliotecas` | O que o bot precisa para compilar e funcionar |
| `testes`, `docs` | Teste das telas, histórico de mudanças e textos de ajuda |

## Arquivos que ficam só no seu PC

Estes arquivos não vão para o repositório. Todos ficam na pasta `dados`, menos os registros, que ficam em `logs`:

| Arquivo | O que guarda |
|---|---|
| `contas.txt` | Contas marcadas. Só identificadores, nenhuma senha |
| `coletas.txt` | Contas com o login de hoje feito |
| `eventos.txt` | Contas com os eventos da semana feitos |
| `nivel.txt` | Níveis escolhidos para turnê e desafio |
| `telegram.txt` | Token do seu bot no Telegram |
| `resumo.txt` | Resumo da última fila |
| `logs/` | Registro e capturas de tela |

## Como funciona por dentro

O ciclo é sempre o mesmo: **capturar** a janela do jogo, **reconhecer** a tela, **decidir** o próximo botão e **apertar**.

- O reconhecimento compara partes da tela com os recortes `.png` da pasta `imagens`. Quando isso não basta, usa o OCR do Windows.
- Os comandos saem pelo teclado ou por um controle de Xbox virtual, usado na mini tela, no pênalti, nos prêmios, no Primeiro Campo e nas boxes.
- Nos eventos, o bot exige duas leituras iguais seguidas antes de apertar um botão.

Os arquivos `.cs` ficam na pasta `codigo`:

| Arquivos | Parte do bot |
|---|---|
| `Painel.cs`, `Visual.cs`, `Barra.cs` | Janela e aparência |
| `Contas.cs`, `Bonus.cs` | Leitura das contas, fila e troca de conta |
| `BonusLogin.cs`, `BonusJanela.cs`, `BonusTexto.cs` | Abertura do jogo, bônus de login, ajuste da janela e OCR |
| `JogoDiario.cs` | Jogo diário e pênalti |
| `Premios.cs`, `Carteira.cs` | Caixa de entrada, Missões, partidas extras e saldo |
| `Boxes.cs` | Boxes grátis |
| `Fluxo.cs`, `Menus.cs`, `Partida.cs`, `Resultado.cs`, `Referencias.cs` | Eventos: reconhecer cada tela e decidir o comando |
| `Nivel.cs` | Níveis de turnê e desafio |
| `Campo.cs`, `Jogador.cs` | Primeiro Campo e o jogador que usa o radar |
| `Fundo.cs`, `Frente.cs` | Mini tela, controle virtual e janela do jogo |
| `Controle.cs` | Verificação e instalação do ViGEmBus |
| `Remoto.cs`, `Telegram.cs`, `Resumo.cs` | Página do navegador, avisos e resumo |
| `Pastas.cs` | Início do programa e lugar de cada arquivo |
| `Carregando.cs` | Janelinha de carregamento ao abrir |
| `Atualizar.cs`, `Versao.cs`, `iniciar.cmd`, `compilar.cmd` | Atualização, versão e compilação |
| `Teste.cs`, `testes/` | Teste automático do reconhecimento de telas |

`Nefarius.ViGEm.Client.dll`, na pasta `bibliotecas`, é a biblioteca de terceiros que conversa com o controle virtual.

## Limites conhecidos

- Só funciona com o jogo em português do Brasil e em 1280 × 720.
- Uma atualização do jogo pode mudar uma tela e fazer o bot parar nela até receber um recorte novo.
- No Primeiro Campo, o jeito de jogar do bot ainda está sendo ajustado, e ele pode não vencer.

O que mudou em cada versão está no [histórico de mudanças](docs/CHANGELOG.md).

As imagens do jogo pertencem à Konami e aos seus licenciantes.
