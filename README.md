# P2P Screen Share: compartilhar tela em grupo, grátis e sem cadastro

Português · [English](README.en.md)

**Compartilhe a tela do PC com os amigos direto de um computador para o outro (P2P).** Grátis, sem conta, sem instalar. Uma alternativa leve ao compartilhamento de tela do Discord, para jogar, estudar, trabalhar ou mostrar algo rápido.

### [⬇ Baixar para Windows (P2PScreenShare-1.0.5.exe)](dist/P2PScreenShare-1.0.5.exe?raw=true)

- **Sem cadastro:** não pede e-mail nem senha. Você escolhe um nome e cria a sala.
- **Direto entre os PCs:** vídeo e som não passam por servidor nosso nem de terceiros, e vão criptografados.
- **Você decide quem entra:** ter o código não basta, alguém da sala precisa aprovar.
- **Até 60 FPS com o som do jogo**, sem vazar a chamada do Discord.
- **Código público:** qualquer pessoa pode ler, conferir e compilar.

## Como usar

1. Escreva seu nome e clique em **Criar sala**.
2. Clique em **Copiar código** e mande para quem vai entrar.
3. A pessoa abre o mesmo programa, cola o código, e você clica em **Permitir**.
4. A sala não tem dono: todos os aprovados podem aceitar, recusar e remover pessoas. Ninguém depende de ninguém: se quem criou sair ou cair, nada muda, e qualquer aprovado pode voltar direto ou reabrir a sala vazia com o mesmo código.
5. Clique em **Compartilhar tela** e escolha monitor, janela ou aba.

## Recursos

- **Várias telas ao mesmo tempo:** mais de uma pessoa pode compartilhar na mesma sala.
- **Som:** envia o som do PC sem o aplicativo do Discord. Desmarque a caixinha para incluir.
- **Qualidade:** quem compartilha escolhe a resolução (de 480p à original) e 15, 30 ou 60 FPS, mesmo durante a transmissão. Valores maiores gastam mais upload por espectador.
- **Volume:** cada espectador ajusta para si o volume de cada tela.
- **Visualização:** clique numa tela para expandir, solte-a numa janela flutuante ou pare de vê-la. A tela que você para de ver deixa de ser enviada para você.
- **Salvo neste PC:** seu nome, idioma, volume, qualidade e as últimas 5 salas, num arquivo cifrado pelo Windows para o seu usuário (`%LOCALAPPDATA%\P2PScreenShare`). **Apagar dados salvos**, na tela inicial, remove tudo. Quem criou uma sala pode reabri-la com o mesmo código.
- **Sem instalar:** usa o Edge (ou Chrome) que já está no PC com um perfil temporário, apagado ao fechar. Só fica o arquivo de preferências.
- **Atualizações:** quando sai uma versão nova, o app mostra o botão **Atualizar**. Ele baixa, reinicia e volta para a mesma sala. Todos numa sala precisam de uma versão compatível, e a sala mostra qual ela usa. O programa só aceita versões assinadas com a chave de quem publica.

## Segurança e privacidade

- Vídeo e som vão direto entre os participantes, criptografados pelo WebRTC.
- O código só permite pedir para entrar. Nomes, telas e dados de conexão usam chaves entregues apenas a quem foi aprovado e trocadas quando alguém sai ou é removido. Quem foi removido só volta se for aprovado de novo.
- Relays MQTT públicos (EMQX, HiveMQ, Mosquitto) ajudam os participantes a se encontrar. Eles veem endereços IP e dados cifrados. Servidores STUN (Google, Cloudflare) também veem endereços IP.
- Participantes aprovados podem ver o IP uns dos outros. Os nomes não são verificados.
- Isto **não é uma ferramenta de anonimato**: se você precisa esconder seu IP, este programa não faz isso.

## Limites

- Windows 11 ou um Windows 10 recente. O `.exe` não tem certificado comercial de assinatura, então o Windows pode mostrar um aviso, e o Defender já marcou uma versão por engano (`Wacatac.B!ml`, um palpite automático). Na dúvida, leia o código e compile você mesmo com o `build.cmd`.
- Algumas redes de empresa e de celular bloqueiam conexões diretas.
- Quem compartilha envia uma cópia do vídeo para cada espectador. A sala aceita até 16 pessoas.

## Perguntas frequentes

**Como compartilhar a tela do PC com os amigos?** Baixe o programa, crie uma sala e mande o código. Quem for assistir abre o mesmo programa e cola o código.

**Dá para usar junto com o Discord?** Sim. Converse por lá e compartilhe a tela por aqui. O som da chamada fica de fora da transmissão.

**Preciso abrir porta no roteador?** Não.

**É grátis? Tem limite de tempo?** É grátis e sem limite de tempo.

**Funciona em qualquer internet?** Na maioria das redes de casa. Algumas redes de empresa, faculdade e celular bloqueiam P2P.

**Funciona no celular, Mac ou Linux?** Por enquanto, só no Windows.

Gostou? Deixe uma ⭐ para mais gente encontrar. Achou um problema? [Abra uma issue](https://github.com/henriemategui/p2p-screen-share/issues).

## Compilar e publicar

O `build.cmd` gera o programa com o compilador que já vem no Windows. O `publish.cmd 1.0.6` compila, assina e envia uma versão nova. A chave privada de assinatura fica no PC de quem publica, fora do repositório. Se você fizer um fork, esvazie `PublicKey` e `Repository`, volte `AppVersion` para `0.0.0` em `P2PScreenShare.cs` e rode `publish.cmd 1.0.0 dono/repositorio`.
