# P2P Screen Share: compartilhar tela em grupo, grátis e sem cadastro

Português · [English](README.en.md)

**Mostre sua tela para os amigos em até 60 FPS, com o som do jogo e sem a conversa do Discord no meio.** Abra um arquivo, mande um código e pronto: a imagem vai direto do seu PC para o deles (P2P).

### [⬇ Baixar para Windows (P2PScreenShare-1.0.7.exe)](dist/P2PScreenShare-1.0.7.exe?raw=true)

Grátis · menos de 1 MB · sem instalar · sem conta · [apareceu um alerta de vírus?](#alerta-de-vírus)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/room-pt-dark.png">
  <img src="docs/room-pt-light.png" alt="Sala do P2P Screen Share com duas pessoas compartilhando a tela ao mesmo tempo e um pedido para entrar esperando aprovação">
</picture>

## Por que usar

| | |
|---|---|
| 🎮 **Feito para jogo** | Até 60 FPS, na resolução original se a sua internet aguentar. |
| 🔇 **Som do jogo, sem a chamada** | O som do PC vai junto e o aplicativo do Discord fica de fora. Você continua ouvindo todo mundo. |
| 👥 **Várias telas juntas** | Mais de uma pessoa pode compartilhar na mesma sala, com até 16 participantes. |
| 🔒 **Só entra quem vocês aprovam** | Ter o código não basta: alguém da sala precisa permitir. |
| ⚡ **Direto entre os PCs** | Vídeo e som vão criptografados, sem passar por servidor nosso nem de terceiros. |
| 🪶 **Abriu, usou, fechou** | Não instala nada e não pede e-mail nem senha. |

Serve para jogar com os amigos, estudar em grupo, ajudar alguém com o PC ou mostrar um trabalho.

## Como usar

Todo mundo precisa do programa: quem mostra a tela e quem assiste.

**1. Abra o programa**

[Baixe o arquivo](dist/P2PScreenShare-1.0.7.exe?raw=true), coloque em uma pasta só dele e dê dois cliques. Se o Windows avisar que não conhece o programa, veja antes [como conferir o arquivo](#alerta-de-vírus).

**2. Entre na mesma sala**

| Quem cria a sala | Quem vai entrar |
|---|---|
| Escreva seu nome e clique em **Criar sala**. | Escreva seu nome. |
| Clique em **Copiar código** e mande para os amigos. | Cole o código e clique em **Entrar**. |
| Quando o pedido aparecer, clique em **Permitir**. | Espere alguém da sala aprovar. |

**3. Mostre sua tela**

Clique em **Compartilhar tela** e escolha um monitor, uma janela ou uma aba. Para parar, clique em **Parar de compartilhar**.

**Bom saber**

- **A sala não tem dono.** Qualquer pessoa aprovada pode aceitar, recusar e remover participantes. Se quem criou sair ou cair, a sala continua.
- **Para voltar depois**, clique na sala em **Salas recentes**. Quem já foi aprovado volta sem pedir de novo, e pode até reabrir a sala vazia com o mesmo código.
- **Para assistir melhor**, clique em uma tela para expandir.

## Se algo não funcionar

| O que acontece | O que fazer |
|---|---|
| A imagem trava ou fica borrada | Quem compartilha pode diminuir a qualidade ou os FPS. Cada espectador a mais gasta mais upload. |
| Uma janela de jogo trava na transmissão | Compartilhe o monitor inteiro em vez da janela. |
| “Não deu para conectar direto” | Uma das redes bloqueia P2P, o que é comum em empresa, faculdade e celular. Tente outra rede. |
| “Código incompleto” | Copie e cole o código inteiro, sem cortar o começo ou o fim. |
| A versão não combina com a da sala | Clique em **Atualizar** ou em **Procurar atualização**. |
| “Som pausado” | Há mais de um Discord aberto. Feche um deles. |

Não resolveu? [Abra uma issue](https://github.com/henriemategui/p2p-screen-share/issues) contando o que aconteceu e qual é a sua versão.

## Todos os recursos

- **Qualidade:** quem compartilha escolhe a resolução (de 480p à original) e 15, 30 ou 60 FPS, mesmo durante a transmissão.
- **Som:** sem o aplicativo do Discord por padrão. Desmarque **Não enviar o som do Discord** para incluir.
- **Volume:** cada espectador ajusta para si o volume de cada tela.
- **Janela flutuante:** solte uma tela por cima dos outros programas.
- **Parar de ver:** a tela que você para de ver deixa de ser enviada para você.
- **Avisos sonoros:** sons curtos quando alguém pede para entrar, entra, sai, abre ou fecha uma tela. Dá para desligar na própria sala.
- **Modo escuro:** segue o Windows, ou você escolhe.
- **Perto do relógio:** a seta na barra de título esconde a janela. A sala e a sua transmissão continuam.
- **Atualizações:** quando sai uma versão nova, o app mostra o botão **Atualizar**. Ele baixa, reinicia e volta para a mesma sala. O programa só aceita versões assinadas com a chave de quem publica.
- **O que fica no PC:** seu nome, idioma, volume, qualidade e as últimas 5 salas, num arquivo cifrado pelo Windows para o seu usuário (`%LOCALAPPDATA%\P2PScreenShare`). **Apagar dados salvos**, na tela inicial, remove tudo. O app usa o Edge (ou Chrome) que já está no PC com um perfil temporário, apagado ao fechar.

## Segurança e privacidade

- Vídeo e som vão direto entre os participantes, criptografados pelo WebRTC.
- O código só permite pedir para entrar. Nomes, telas e dados de conexão usam chaves entregues apenas a quem foi aprovado e trocadas quando alguém sai ou é removido. Quem foi removido só volta se for aprovado de novo.
- Relays MQTT públicos (EMQX, HiveMQ, Mosquitto) ajudam os participantes a se encontrar. Eles veem endereços IP e dados cifrados. Servidores STUN (Google, Cloudflare) também veem endereços IP.
- Participantes aprovados podem ver o IP uns dos outros. Os nomes não são verificados.
- Isto **não é uma ferramenta de anonimato**: se você precisa esconder seu IP, este programa não faz isso.
- Deixe o `.exe` em uma pasta só dele. O Windows permite que um arquivo `.config` plantado ao lado de um programa rode código junto com ele, então evite abrir o app em uma pasta cheia de downloads desconhecidos.
- O programa se recusa a rodar como administrador: ele não precisa disso.

## Alerta de vírus

O Windows, o navegador ou o antivírus podem avisar ao baixar ou abrir o programa. O Microsoft Defender já marcou a versão 1.0.1 como `Trojan:Win32/Wacatac.B!ml`. O final `!ml` quer dizer que foi uma estimativa automática (aprendizado de máquina), e não a identificação de um vírus conhecido. Acreditamos que seja um falso positivo.

**Por que isso acontece**

- O programa é novo e pouca gente baixou, então ainda não tem reputação.
- O `.exe` não tem certificado comercial de assinatura, que é pago.
- Ele captura o som do PC, abre o navegador e se atualiza sozinho. Tudo isso faz parte do que ele promete, mas também chama a atenção de antivírus.

**Como conferir**

1. Baixe somente desta página.
2. Confira se o arquivo chegou inteiro e sem alteração. No PowerShell, dentro da pasta do download, rode o comando abaixo e compare com a segunda linha de [`dist/update.txt`](dist/update.txt):

   ```powershell
   Get-FileHash .\P2PScreenShare*.exe
   ```

   Isso mostra que o arquivo é o mesmo publicado aqui. Não prova, sozinho, que ele é seguro.
3. Para não depender da nossa palavra, leia o código ([`P2PScreenShare.cs`](P2PScreenShare.cs) e [`index.html`](index.html)) e compile você mesmo com o `build.cmd`.

**Se o alerta aparecer**

- Não desligue o antivírus. Se ficar em dúvida, não abra o arquivo.
- Você pode [enviar o arquivo para análise da Microsoft](https://www.microsoft.com/wdsi/filesubmission) como possível falso positivo.
- [Conte para a gente](https://github.com/henriemategui/p2p-screen-share/issues) a versão do programa e o nome exato do alerta.

## Limites

- Windows 11 ou um Windows 10 recente.
- Algumas redes de empresa e de celular bloqueiam conexões diretas.
- Quem compartilha envia uma cópia do vídeo para cada espectador. A sala aceita até 16 pessoas.

## Perguntas frequentes

**Dá para usar junto com o Discord?** Sim. Converse por lá e compartilhe a tela por aqui. O som da chamada fica de fora da transmissão.

**Preciso abrir porta no roteador?** Não.

**É vírus?** O código é público e dá para conferir. Veja [por que o antivírus pode avisar](#alerta-de-vírus).

**É grátis? Tem limite de tempo?** É grátis e sem limite de tempo.

**Funciona em qualquer internet?** Na maioria das redes de casa. Algumas redes de empresa, faculdade e celular bloqueiam P2P.

**Funciona no celular, Mac ou Linux?** Por enquanto, só no Windows.

Gostou? Deixe uma ⭐ para mais gente encontrar. Achou um problema? [Abra uma issue](https://github.com/henriemategui/p2p-screen-share/issues).

## Compilar e publicar

O `build.cmd` gera o programa com o compilador que já vem no Windows. O `publish.cmd 1.0.8` compila, assina e envia uma versão nova. A chave privada de assinatura fica no PC de quem publica, fora do repositório. Se você fizer um fork, esvazie `PublicKey` e `Repository`, volte `AppVersion` para `0.0.0` em `P2PScreenShare.cs` e rode `publish.cmd 1.0.0 dono/repositorio`.
