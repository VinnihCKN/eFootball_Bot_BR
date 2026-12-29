# Efootball Bot BR

Para instruções detalhadas, veja `LEIA-ME.txt`.

## Atualização de instalações antigas

Com o bot fechado, copie os arquivos locais de contas, coletas, eventos, nível e Telegram da antiga pasta `V1` para a pasta `dados`, sem substituir dados existentes. Abra `iniciar.cmd` na raiz e ajuste os atalhos.

## Painel do bot

![Painel do bot com prévia do campo, contadores e controles](prints/hud.png)

A etapa atual indica como começar. Feche o jogo, selecione as contas e marque as tarefas: Login diário, Evento semanal e Pegar habilidades funcionam sozinhas ou juntas. A transmissão aparece durante o evento em mini tela.

[Ver mudanças e resultados dos testes](CHANGELOG.md)

## Instalar em outro PC

1. Instale o Git: `winget install --id Git.Git -e` (depois feche e abra o PowerShell).
2. O bot precisa do controle virtual ViGEmBus. Se ele faltar, o próprio bot avisa ao abrir e oferece instalar. Para instalar antes: `winget install --id ViGEm.ViGEmBus -e`.
3. Baixe o bot: `git clone https://github.com/VinnihCKN/eFootball_Bot_BR.git`
4. Abra `iniciar.cmd`. Ele compila na primeira vez e abre o bot.

## Atualizar

Ao abrir o executável ou iniciar.cmd, o bot consulta o GitHub e aplica novas versões automaticamente. Sem conexão ou sem acesso, abre a cópia local. O botão Atualizar bot permite verificar de novo.
Contas marcadas e checks (`contas.txt`, `coletas.txt`, `eventos.txt`) ficam na pasta `dados`, só no PC, e não são apagados.
