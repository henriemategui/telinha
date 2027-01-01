# P2P Screen Share

[English](README.md) · Português

Compartilhe sua tela com uma ou mais pessoas, direto de um PC para o outro. Um `.exe` pequeno e portátil para Windows: abra, use e feche.

**[Baixar P2PScreenShare.exe](dist/P2PScreenShare.exe?raw=true)**

1. Escreva seu nome e clique em **Criar sala**.
2. Clique em **Copiar código** e mande para quem vai entrar.
3. A pessoa abre o mesmo programa, cola o código, e você clica em **Permitir**.
4. Clique em **Compartilhar tela** e escolha monitor, janela ou aba.

- **Som:** envia o som do PC sem o aplicativo do Discord.
- **Qualidade:** quem compartilha escolhe a resolução (de 480p à original) e 15, 30 ou 60 FPS, mesmo durante a transmissão. Valores maiores gastam mais upload por espectador.
- **Volume:** cada espectador ajusta para si o volume de cada tela.
- **Visualização:** clique numa tela para expandir ou solte-a numa janela flutuante.
- **Sem instalar e sem deixar resíduo:** usa o Edge (ou Chrome) que já está no PC com um perfil temporário, apagado ao fechar.
- **Atualizações:** quando sai uma versão nova, a tela inicial mostra o botão **Atualizar**. O programa só aceita versões assinadas com a chave de quem publica.

## Segurança

- Vídeo e som vão direto entre os participantes, criptografados pelo WebRTC.
- O código só permite pedir para entrar. Nomes, telas e dados de conexão usam uma chave entregue apenas a quem foi aprovado e trocada quando alguém é removido.
- Relays MQTT públicos (EMQX, HiveMQ, Mosquitto) ajudam os participantes a se encontrar. Eles veem endereços IP e dados cifrados. Servidores STUN (Google, Cloudflare) também veem endereços IP.
- Participantes aprovados podem ver o IP uns dos outros. Os nomes não são verificados.

## Limites

- Windows 11 ou um Windows 10 recente. O `.exe` não tem certificado comercial de assinatura, então o Windows pode mostrar um aviso.
- Algumas redes de empresa e de celular bloqueiam conexões diretas.
- Quem compartilha envia uma cópia do vídeo para cada espectador. A sala aceita até 16 pessoas.

## Compilar e publicar

O `build.cmd` gera o programa com o compilador que já vem no Windows. O `publish.cmd 1.0.1` compila, assina e envia uma versão nova. A chave privada de assinatura fica no PC de quem publica, fora do repositório. Se você fizer um fork, esvazie `PublicKey` e `Repository`, volte `AppVersion` para `0.0.0` em `P2PScreenShare.cs` e rode `publish.cmd 1.0.0 dono/repositorio`.
