# Megaplano — Novo sistema de replay do HoryTweaks

Substituição completa do sistema de replay atual (replay 2D + vídeo POV) por um
sistema novo, em fases, com três pilares:

1. **Gravação rica no mod** — partidas gravadas como arquivos portáteis em
   `Documentos/ReplaysHT`, com muito mais dados do que hoje (chat, pets, câmera
   do jogador, uso de sistemas, tarefas individuais, portas, opções da sala).
2. **Estúdio dentro do jogo** — visualizador reescrito: câmera livre/seguindo,
   linha do tempo por faixas, killfeed, placar, chat, visão de jogador, análise
   de álibi e votos, mapa de calor, cena cinematográfica e exportação de vídeo.
3. **App desktop companion (fase final)** — visualizador externo que lê a mesma
   pasta e reutiliza o `HoryTweaks.Core`, com kit de arte extraído do jogo do
   próprio usuário.

Decisões tomadas com o autor do mod:

- Arquitetura **híbrida**: estúdio completo in-game primeiro; app externo depois.
- Escopo **completo**: análise/investigação, câmera cinematográfica, exportação
  de vídeo, compartilhamento.
- **Substituição total**: o replay 2D atual é substituído pelo estúdio; a
  gravação de vídeo POV é removida; replays `.htmatch` antigos migram.

Princípios inegociáveis (valem para todas as fases):

- **Anti-cheat**: nada do conteúdo gravado pode ser lido ou exibido durante uma
  partida (`MatchHistoryRules.CanView` continua sendo o portão único).
- **Nada de telemetria**: tudo local, na pasta do usuário.
- **Core Unity-free**: toda lógica de formato/playback/análise/cena/exportação
  vive em `HoryTweaks.Core` (net6.0, sem Unity) para ser testada em
  `HoryTweaks.Tests` e reutilizada pelo app externo. Unity entra só na borda
  (captura e renderização).
- **Privacidade no compartilhamento**: anonimização de nomes/chat é opção de
  primeira classe em tudo que sai da máquina.

---

## Formato de arquivo — `.htmatch` v3

Mantemos a extensão e o contêiner (gzip + JSON + blob binário de posições) e
evoluímos o documento para a versão 3. O codec continua aceitando v1/v2.

Mudanças no modelo (`Horytweaks.Core/MatchHistory/MatchRecord.cs`):

- `MatchEvent` ganha **payload de texto** opcional (`string? Text`) — necessário
  para chat e rótulos.
- Novos `MatchEventKind`:
  - `ChatMessage` (ator, texto)
  - `TaskComplete` (ator, value = tipo da tarefa, posição)
  - `DoorOpen` / `DoorClose` (value = sistema/porta, posição)
  - `SystemUseStart` / `SystemUseEnd` (value = Admin, Câmeras, Vitais, Doorlog,
    Mapa de sabotagem, Tirolesa etc.)
  - `PlayerJoin` / `PlayerLeave` já cobertos parcialmente por `Disconnect`;
    `Disconnect` permanece.
- `MatchPlayer` ganha `PetId` e `NamePlateId` (completam os cosméticos).
- Novo bloco **`MatchSetup`** no registro: opções da sala relevantes à
  reconstrução — visão de tripulante/impostor, velocidade, kill cooldown,
  mapa, modo, impostores, e `ServerRegion`/nome do host omitidos por privacidade.
- Nova trilha **`CameraTrack`**: amostras (tempo, x, y, zoom/orthographicSize)
  da câmera do jogador local durante a partida — base do modo "reviver pela
  minha câmera".
- `StartedUtc` já existe e vira a âncora de alinhamento com gravações externas
  (ver Fase 4).

O blob binário de posições mantém o layout atual (já compacto). Flags ganham
bit `Disconnected`/`Invisible` se necessário.

Taxa de amostragem: manter 200 ms. Orçamento: partida de 60 min ≈ 18k frames
× ~10 jogadores ≈ poucos MB antes do gzip — aceitável.

---

## Fase 0 — Fundação: pasta nova, formato v3, captura ampliada, fim do POV

**Objetivo**: a partida passa a ser gravada em `~/Documentos/ReplaysHT` com
todos os dados que as fases seguintes consomem; o vídeo POV sai de cena.

### 0.1 Armazenamento

- Nova resolução de pasta em `MatchHistoryStore`: raiz =
  `Environment.GetFolderPath(MyDocuments)/ReplaysHT` (fallback para
  `Better_Data/MatchHistory` se a pasta de documentos não existir/resolver).
- Subpastas: raiz (replays), `exports/` (vídeos e pacotes), `kit/` (Fase 6).
- **Migração única**: na primeira execução, mover `Better_Data/MatchHistory/*.htmatch`
  para a pasta nova (move, não copia; falha de IO não derruba o jogo). Os `.mp4`
  de POV antigos **não migram** — a feature morre; limpar junto com a remoção.
- Retenção: hoje é por contagem/tamanho pensado para vídeo. Nova regra para
  replays: manter no máximo N=100 partidas ou 512 MiB (replays são pequenos;
  confirmar números com o autor).

### 0.2 Codec v3 + captura ampliada

- `MatchRecord`/`MatchRecordCodec` v3 conforme modelo acima; testes de
  round-trip e de leitura de v1/v2 em `tests/HoryTweaks.Tests/MatchHistory`.
- `MatchRecorder`:
  - amostra da câmera local junto do frame de posições;
  - snapshot das opções da sala no `Begin` (de `GameOptionsManager`/
    `IGameOptions` vigente).
- `MatchRecorderPatch` — novos pontos de gancho Harmony:
  - chat (`ChatController.AddChat` / `SendChat`) — texto, autor, hora;
  - conclusão de tarefa individual (`PlayerControl.CompleteTask`/`RpcCompleteTask`)
    com tipo e posição;
  - uso de sistemas (`PlayerControl.RpcUseSystem`/`UseSystem` — Admin, Security,
    Vitals, Doorlog, SabotageMap);
  - portas (`PlainDoor`/`DoorBreakerGame` abrir/fechar) nos mapas que têm;
  - revisitar kills/reports/votos/ejeções/vent/shift/protect já existentes.
- Pets/nameplates entram no `MatchPlayer` no `Finish`.

### 0.3 Remoção do vídeo POV

- Removem-se: `MatchVideoRecorder`, `MatchVideoCaptureBehaviour`,
  `NativeAsyncGpuReadback`, `NativePlatform`, `OpenH264Provisioner` e a UI de
  "Abrir Vídeo" no histórico; configurações e strings ligadas ao POV.
- **Preservam-se** (serão reusados na Fase 4): `IMatchVideoEncoder`,
  `OpenH264Mp4Encoder`, `MediaFoundationMp4Encoder`, `FfmpegMp4Encoder`,
  `Mp4AvcMuxer`, `FfmpegLocator`, `FfmpegFramePacer`, `PixelConverter` —
  movidos para um namespace neutro (`HoryTweaks.Core.Video`), pois deixam de ser
  "vídeo de partida POV" e viram infraestrutura de exportação.
- Changelog/README atualizados.

**Critério de aceite**: partida real gera `.htmatch` v3 na pasta nova com chat,
tarefas, sistemas, portas, pets e trilha de câmera; testes do codec verdes;
nenhum resíduo de POV no build; replay antigo v2 continua abrindo.

---

## Fase 1 — Estúdio in-game: base de renderização e playback

**Objetivo**: substituir a tela de partida atual por um estúdio completo de
visualização, usando a arte real do jogo (que já está carregada — não precisa
de kit dentro do jogo).

### 1.1 Renderização da partida

- `ReplayStage` (novo, Unity): cena de replay isolada dentro da tela do estúdio —
  mapa real via Addressables (como hoje), mas agora com:
  - bonecos completos animados (idle/walk/ghost) com chapéu, pele, viseira **e pet**,
    reutilizando `MatchHistoryAssets` ampliado;
  - corpos no chão, ícones de duto, invisibilidade, metamorfose (já existem parcialmente);
  - **killfeed** no canto superior direito (linhas de morte/ejeção com tempo de
    vida ~5 s, killer visível conforme opção de impostores);
  - **placar** no topo: tarefas concluídas/total estimado, vivos, relógio da partida;
  - **chat** renderizado como feed lateral/flutuante sincronizado ao tempo;
  - sombra/visão: modo "visão de X" aplica máscara circular com o raio de visão
    das opções gravadas (impostor/tripulante), escondendo o que estaria fora da
    vista — reusa shader simples de círculo ou sprite de máscara.
- Câmera do estúdio: arrastar = pan, roda/pinça = zoom, tocar no jogador = seguir;
  três modos: **livre**, **mapa inteiro**, **seguindo jogador**; mais o quarto
  modo **câmera da partida** (reproduz a `CameraTrack`).

### 1.2 Linha do tempo e transporte

- Barra com **faixas coloridas por categoria** (mortes, reuniões/votações,
  sabotagens, sistemas, marcas); arrastar = scrub, tocar na faixa = pular,
  roda/pinça = zoom da linha; legenda de cores.
- Transporte: play/pause, ±5 s, início/fim, anterior/próximo evento,
  velocidades 0,25×–8×.
- Caixa de evento flutuante por ~3 s quando algo acontece.
- Tela cheia do estúdio (esconde chrome, um toque mostra controles, somem em 3 s).

### 1.3 Painel e lista de partidas

- Aba **Resumo**: vencedor, duração, mapa, jogadores, lista de momentos (toque = ir).
- Aba **Jogadores**: elenco; tocar = seguir; filtros de exibição (nomes,
  fantasmas, impostores, pets, efeitos, rastro).
- Lista de partidas repaginada: cartões com miniatura do mapa, data, duração,
  jogadores, vencedor; a mais nova em cima; resumo cacheado em `.resumo.json`
  ao lado do replay para não decodificar tudo na listagem.

**Critério de aceite**: abrir um replay v3 e assistir a partida inteira com
bonecos reais animados, killfeed, placar e chat sincronizados; câmera livre/
seguindo/mapa/visão funcionando; nada vaza para partida em andamento (portões).

---

## Fase 2 — Análise e investigação

**Objetivo**: transformar o estúdio em ferramenta de investigação pós-partida.

### 2.1 Base de dados estática dos mapas

- Recurso embutido `mapdata.json` por mapa (Skeld, Mira, Polus, Airship, Fungle,
  +Dleks): polígonos/retângulos de salas com nomes pt-BR, posições de tarefas
  com tipo, dutos, portas, câmeras.
- Gerado uma vez a partir dos prefabs do jogo em dev (ferramenta interna ou
  script manual) e versionado como recurso — teste de sanidade garante mapas
  cobertos.

### 2.2 Aba Álibi

- Lista as mortes; para cada uma: **mesma sala**, **perto (< 5 m)**, **longe**,
  calculados pelo frame mais próximo do evento com a base de salas.
- Tocar numa morte na linha do tempo/killfeed abre o álibi direto.
- "Sozinho com a vítima" destacado.

### 2.3 Aba Votos

- Por reunião: quem votou em quem, quem pulou, quem era impostor/inocente;
  "votou em impostor" × "votou em inocente".
- **Quem enganou quem**: ranking de quantos votos errados cada jogador induziu
  (votos em inocentes na mesma votação em que o indutor votou no mesmo alvo ou
  puxou a discussão — heurística simples: votos errados no alvo defendido).

### 2.4 Mapa de calor e visão

- Overlay de calor com filtros: **onde morreram**, **onde chamaram reunião**,
  **onde ficaram parados**, **onde fizeram tarefas** — grade de densidade por
  amostragem dos frames (implementação em `HoryTweaks.Core`, testada).

### 2.5 Resumo editorial

- Nota **"esta partida rende vídeo?"**: heurística somando mortes próximas no
  tempo, ejeções (peso maior quando sai tripulante), sabotagens críticas
  (reator/O2), reports e reta final; classifica trechos para short × vídeo longo.
- **Melhores trechos**: lista navegável que posiciona o tempo.
- **Capítulos para YouTube**: agrupa acontecimentos a menos de 10 s no mesmo
  capítulo, exige mínimo de 3, cópia com um clique; opção "nomes escondidos"
  (Jogador 1, 2, 3…).
- **Copiar marcas**: uma linha por acontecimento (hora da partida · relógio real).

**Critério de aceite**: todas as abas populam a partir de um replay real; Core
de análise com testes unitários cobrindo álibi, votos, calor, nota e capítulos.

---

## Fase 3 — Câmera cinematográfica (cena)

**Objetivo**: dirigir a câmera do replay por pontos-chave, sem virar editor de
vídeo — a cena só diz onde a câmera vai e a que velocidade o replay anda.

- Modelo em Core: `MatchScene` = lista ordenada de `ScenePoint` (tempo, ação:
  posição/zoom livre ou seguir jogador, velocidade de reprodução, zoom, força de
  interpolação, flag `auto`).
- Persistência: sidecar `<arquivo>.scene.json` ao lado do replay; cena anterior
  preservada em `.scene.anterior.json` quando uma predefinição substitui.
- Editor: "+ Ponto aqui" (usa hora e câmera atuais), edição de pontos, limpar,
  câmera automática (**desligada** × **cinematográfica** — gera pontos `auto`
  seguindo ação: mortes, reports, corredores finais); mexer na câmera desliga a
  cena até reativar.
- **Predefinições** (preenchem a cena): *Short de morte*, *Reação ao report*,
  *Reta final* — zoom 2,5× no jogador do ponto, recorte de ±5 s em torno do
  momento, velocidade 0,5× em impacto.
- Playback respeita a cena: interpola posição/zoom entre pontos e aplica
  velocidade do ponto (0,5× dobra a duração exportada — ver Fase 4).

**Critério de aceite**: montar uma cena manual, salvar, reabrir o replay e ver a
cena intacta; predefinições geram cena coerente; exportação (Fase 4) respeita a
cena no tempo e na câmera.

---

## Fase 4 — Exportação de vídeo e pacote para editor

**Objetivo**: renderizar o replay para arquivos de vídeo reais, dentro do jogo.

### 4.1 Renderizador offscreen determinístico

- `ReplayFrameRenderer` (Unity): renderiza o `ReplayStage` para `RenderTexture`
  em resolução/fps fixos, tempo avançando em passo exato (1/fps ÷ velocidade da
  cena), sem depender do tempo real — exportação de 10 s de partida leva o tempo
  que levar, com progresso e cancelamento.
- Layouts: **deitado 16:9** e **em pé 9:16** (recompõe HUD: killfeed/placar
  dentro da tela), 720p/1080p/1440p/2160p, 30/60 fps.

### 4.2 MP4 direto

- Encode com a infraestrutura preservada: `MediaFoundationMp4Encoder` no
  Windows, fallback `OpenH264Mp4Encoder`, fallback pipe para ffmpeg.
- Trecho: tempos `de/até` ou "trecho da cena"; sem cena marcada, ±5 s do agora.
- Saída em `Documentos/ReplaysHT/exports/`; ao terminar: abrir pasta /
  compartilhar arquivo.

### 4.3 Camadas transparentes e pacote para editor (via ffmpeg)

- Reusa `FfmpegLocator` (winget `Gyan.FFmpeg` como instrução de instalação).
- Exporta **três vídeos independentes com alfa**: mapa (`ProRes 4444 .mov` ou
  `VP9 .webm`), killfeed, placar — fundo transparente real (canal alfa do
  render target).
- **Pacote para o editor**: pasta com os 3 vídeos + `marcas.xml` (xmeml Final
  Cut 7 — importa no DaVinci/Premiere) + `legendas.srt` (acontecimentos e chat
  no tempo — CapCut) + `cena.json` + `LEIA-ME.txt` explicando o uso.

### 4.4 Mapa por cima de gravação externa

- Escolher arquivo de gravação (mkv/mp4/mov/flv/ts); alinhamento pelo relógio:
  o `.htmatch` tem `startedUtc`; o vídeo é localizado pelo timestamp do nome
  (padrão OBS `aaaa-mm-dd hh-mm-ss`) ou `creation_time` via ffprobe; ajuste
  manual fino (±s) disponível.
- Saída: vídeo com o minimapa no canto escolhido (inferior esquerdo desligado
  por padrão — espaço da facecam), tamanho P/M/G, killfeed/placar opcionais,
  áudio copiado/convertido para AAC; trechos fora da partida passam sem o mapa.

**Critério de aceite**: exportar MP4 16:9 e 9:16 de um trecho; gerar pacote com
3 camadas que abrem no DaVinci com alfa; sobrepor minimapa num vídeo de teste
com alinhamento correto de relógio; tudo com cancelamento seguro (arquivo
parcial apagado).

---

## Fase 5 — Compartilhamento

**Objetivo**: mandar a partida para outra pessoa sem exigir nada instalado.

- **Arquivo leve** `.htshare`: cópia do `.htmatch` regravada sem nomes reais
  (Jogador N), sem chat (opcional), recompressão máxima — pequeno o bastante
  para mensageiro. Abre no estúdio do HoryTweaks.
- **Página HTML única**: arquivo `.html` autônomo — dados JSON embutidos +
  imagem do mapa em base64 + player em canvas (play/pause, 1×/2×/4×, barra de
  tempo, legenda de eventos, marcadores simplificados: bolinhas coloridas com
  nome/inicial). Abre em qualquer navegador, inclusive celular.
- Tela **Compartilhar** no estúdio: escolhe formato, liga/desliga "esconder
  nomes" e "esconder chat", salvar em arquivo / copiar arquivo.

**Critério de aceite**: HTML abre no navegador do celular e mostra a partida
inteira; `.htshare` abre no estúdio; nenhum nome real vaza quando a opção de
esconder está ligada (teste automatizado varre o arquivo gerado).

---

## Fase 6 — App desktop companion

**Objetivo**: assistir e exportar replays com o jogo fechado.

- Novo projeto `src/HoryTweaks.ReplayViewer` (Avalonia, net8+): lista partidas de
  `Documentos/ReplaysHT`, estúdio com paridade de playback/cena/análise,
  exportação ffmpeg (mais simples fora do IL2CPP).
- **Kit de arte**: o mod ganha comando em Modo Livre ("Gerar kit de replay") que
  exporta para `Documentos/ReplaysHT/kit/` os sprites necessários (pedaços dos
  mapas, frames de walk/idle/ghost, offsets de chapéu/viseira/pele, pets) — a
  arte sai da instalação do próprio usuário, nunca é redistribuída. Sem kit, o
  app desenha bolinhas estilizadas e exibe o guia de geração.
- `HoryTweaks.Core` já está Unity-free: codec, playback, análise, cena e
  capítulos são compartilhados sem duplicação. O que ainda estiver acoplado a
  Unity na borda errada é movido nessa fase.
- Empacotamento: zip portable Windows primeiro; Linux/macOS conforme demanda.

**Critério de aceite**: abrir o app sem o jogo, assistir um replay com arte do
kit, exportar mp4; kit ausente degrada graciosamente.

---

## Fase 7 — Limpeza final

- Remoção do menu/viewer antigo que sobrar, strings mortas, configs mortas.
- README/CHANGELOG: novo sistema, pasta nova, fim do POV, migração.
- Revisão de privacidade: nada de nomes em logs; relatorio de diagnóstico
  redige caminhos de replay.

---

## Ordem de execução e dependências

```
Fase 0 ──► Fase 1 ──► Fase 2 ─┬─► Fase 3 ──► Fase 4 ──► Fase 5 ──► Fase 6 ──► Fase 7
                              └─ (2 e 3 podem intercalar; 4 depende de 1+3; 5 depende de 1)
```

- Cada fase termina com o mod buildando, testes verdes e feature usável —
  nada de branch longa quebrada.
- Fase 0 é pré-requisito absoluto: formato v3 define tudo que vem depois.
- Estimativa de complexidade relativa: Fase 1 e Fase 4 são as maiores; Fase 6 é
  grande mas isolada; Fases 2/3/5 são médias e independentes entre si.

## Riscos e decisões abertas

1. **Placar de tarefas**: total de tarefas da partida precisa ser estimado —
   gravar contagem de tarefas atribuídas por jogador no início (entra no setup v3).
2. **Raio de visão**: depende das opções da sala; se a partida for de mod de
   host que altera visão dinamicamente, a visão é aproximada — documentado.
3. **Dleks e mapas de mod**: base de salas cobre os 6 mapas oficiais; mapa
   desconhecido degrada para replay sem nomes de sala no álibi.
4. ** ffmpeg em IL2CPP**: o pipe de rawvideo para ffmpeg já existe no caminho de
   código atual e é preservado; ProRes/alpha dependem dele — usuário sem ffmpeg
   ainda exporta MP4 opaco.
5. **Tamanho do replay**: chat e trilha de câmera crescem pouco; orçamento de
   512 MiB/100 partidas será revisado na Fase 0 com números reais.
6. **Encenação de cenas inventadas** (roteiros com personagens fingindo ações):
   mecânica interessante, mas fora do escopo aprovado — candidata a fase futura.
