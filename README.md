# P2P Screen Share

[English](#english) · [Português](#português)

## English

Share your screen with one or more people, directly from PC to PC. One small portable Windows `.exe`: open it, use it, close it.

**[Download P2PScreenShare.exe](dist/P2PScreenShare.exe?raw=true)**

1. Enter your name and click **Create room**.
2. Click **Copy code** and send it to whoever is joining.
3. They open the same program, paste the code, and you click **Allow**.
4. Click **Share screen** and pick a monitor, window or tab.

- **Sound:** sends the PC's sound without the Discord desktop app.
- **Views:** click a screen to expand it, or pop it out into a floating window.
- **No install, nothing left behind:** it uses the Edge (or Chrome) already on the PC with a temporary profile, deleted on exit.
- **Updates:** when a new version is out, the start screen shows an **Update** button. The program only accepts versions signed with the publisher's key.

### Security

- Video and sound go directly between participants, encrypted by WebRTC.
- The code only lets someone ask to join. Names, screens and connection data use a key that is handed only to approved people and replaced when someone is removed.
- Public MQTT relays (EMQX, HiveMQ, Mosquitto) help the participants find each other. They see IP addresses and encrypted data. STUN servers (Google, Cloudflare) also see IP addresses.
- Approved participants can see each other's IP address. Names are not verified.

### Limits

- Windows 11, or a recent Windows 10. The `.exe` has no commercial code-signing certificate, so Windows may show a warning.
- Some company and mobile networks block direct connections.
- The sharer uploads one copy of the video per viewer. Rooms hold up to 16 people.

### Build and publish

`compilar.cmd` builds the program with the compiler that ships with Windows. `publicar.cmd 1.0.1` builds, signs and pushes a new version. The private signing key stays on the publisher's PC, outside the repository. If you fork this project, clear `ChavePublica` and `Repositorio`, set `Versao` back to `0.0.0` in `P2PScreenShare.cs`, then run `publicar.cmd 1.0.0 owner/repository`.

## Português

Compartilhe sua tela com uma ou mais pessoas, direto de um PC para o outro. Um `.exe` pequeno e portátil para Windows: abra, use e feche.

**[Baixar P2PScreenShare.exe](dist/P2PScreenShare.exe?raw=true)**

1. Escreva seu nome e clique em **Criar sala**.
2. Clique em **Copiar código** e mande para quem vai entrar.
3. A pessoa abre o mesmo programa, cola o código, e você clica em **Permitir**.
4. Clique em **Compartilhar tela** e escolha monitor, janela ou aba.

- **Som:** envia o som do PC sem o aplicativo do Discord.
- **Visualização:** clique numa tela para expandir ou solte-a numa janela flutuante.
- **Sem instalar e sem deixar resíduo:** usa o Edge (ou Chrome) que já está no PC com um perfil temporário, apagado ao fechar.
- **Atualizações:** quando sai uma versão nova, a tela inicial mostra o botão **Atualizar**. O programa só aceita versões assinadas com a chave de quem publica.

### Segurança

- Vídeo e som vão direto entre os participantes, criptografados pelo WebRTC.
- O código só permite pedir para entrar. Nomes, telas e dados de conexão usam uma chave entregue apenas a quem foi aprovado e trocada quando alguém é removido.
- Relays MQTT públicos (EMQX, HiveMQ, Mosquitto) ajudam os participantes a se encontrar. Eles veem endereços IP e dados cifrados. Servidores STUN (Google, Cloudflare) também veem endereços IP.
- Participantes aprovados podem ver o IP uns dos outros. Os nomes não são verificados.

### Limites

- Windows 11 ou um Windows 10 recente. O `.exe` não tem certificado comercial de assinatura, então o Windows pode mostrar um aviso.
- Algumas redes de empresa e de celular bloqueiam conexões diretas.
- Quem compartilha envia uma cópia do vídeo para cada espectador. A sala aceita até 16 pessoas.

### Compilar e publicar

O `compilar.cmd` gera o programa com o compilador que já vem no Windows. O `publicar.cmd 1.0.1` compila, assina e envia uma versão nova. A chave privada de assinatura fica no PC de quem publica, fora do repositório. Se você fizer um fork, esvazie `ChavePublica` e `Repositorio`, volte `Versao` para `0.0.0` em `P2PScreenShare.cs` e rode `publicar.cmd 1.0.0 dono/repositorio`.
