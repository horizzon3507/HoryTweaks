# HoryTweaks — notas para agentes

## Verificação

- Build: `dotnet build HoryTweaks.sln -c Release --nologo -v minimal` (0 erros exigidos)
- Testes: `dotnet test tests/HoryTweaks.Tests/HoryTweaks.Tests.csproj -c Release --nologo -v minimal`
- Ambos devem rodar serializados — use mutex: `while ! mkdir /tmp/htbuild-lock 2>/dev/null; do sleep 3; done; <comando>; rmdir /tmp/htbuild-lock` (remova lock presa >5min)

## Arquitetura

- `HoryTweaks.Core` (net6.0) é Unity-free de propósito: toda lógica testável (codec, análise, cena, compartilhamento, vídeo) vive lá. O projeto do mod compila os fontes do Core por inclusão — APIs do Core são `internal` e aparecem nos dois assemblies.
- Lógica Unity/BepInEx vive em `src/HoryTweaks/Features/`. O plugin de produção é IL2CPP e não carrega em testes.
- Strings de UI: nunca literais — chaves em `src/HoryTweaks/Resources/Lang/en_US.json` viram campos tipados `TranslationStrings.<Chave_Com_Underscore>` via source generator; fallback automático para inglês nas outras 15 línguas. pt_BR deve ser traduzido sempre.

## Replay (sistema novo)

- Replays v3 em `Documentos/ReplaysHT` (100 partidas / 512 MiB). Codec versionado: nunca renumerar valores persistidos de `MatchEventKind`.
- Anti-cheat: `MatchHistoryRules.CanView` é o portão único de leitura — nada de replay pode ser lido/mostrado durante partida.
- Estúdio in-game em `Features/ReplayStudio/` + `MatchHistoryMenu`; integrações externas usam `ReplayStudioIntegration.RegisterHandler` e o snapshot imutável, nunca estado interno do menu.
