# Travamentos na build — o que foi corrigido e o que medir

## Corrigido (com evidência no código)

| Problema | Onde | Correção |
|---|---|---|
| `FindFirstObjectByType<PhotoCamera>()` chamado todo frame por 7 scripts (via `RadioMessageUI.CameraOpen`) | `RadioMessageUI.cs` | `PhotoCamera.Current` guardado no `Awake` |
| Save conferia mudanças todo frame, com várias buscas na cena e contagem de peças e baterias | `GameSave.cs` | Confere 1 vez por segundo |
| Save gravava o arquivo na thread principal e codificava as fotos em PNG a cada save | `GameSave.cs` | Gravação em `Task.Run` (arquivo temporário e troca); PNG de cada foto é gerado só uma vez |
| Ícone de interação procurava âncora e renderers do alvo todo frame | `InteractionIcon.cs`, `Door.cs` | Guarda em cache quando o alvo muda |
| Tradução refazia a regex em textos que mudam todo frame (REC, contadores) | `Localization.cs` | Cache dos últimos 512 textos traduzidos por idioma |
| Save antigo (F5/F9, salvamento a cada 3 min com mensagens na tela) | `PlayerSave.cs` | Desligado; o `GameSave` substitui |
| `Debug.Log` do ponto de foto em build final | `PhotoLocation.cs` | Só em Development Build |

## Suspeito, mas precisa de profiling

- **Mobília nova** (o commit "Um pouco da mobilia, ta lagando"): 493 objetos da cena Principal estão sem nenhuma flag de estático. Isso impede static batching e occlusion culling. O item de gráficos (LOD e occlusion) trata disso.
- **Luzes:** 17 luzes, todas em tempo real, sendo 4 com sombra. Ver no Frame Debugger quantos passes de sombra existem por frame.
- **16 MeshColliders:** conferir se algum é de móvel com muitos polígonos (Physics no Profiler).
- **Pós-processamento:** paleta retrô em tela cheia, vários Volumes e motion blur. Medir a GPU com o Profiler (módulo GPU).
- **IA do Enemy:** raycasts de visão e o `SphereCastAll` de bloqueio de parede rodam todo frame. Medir em `TemporalEraserController.LateUpdate`.

## Como medir

1. **Development Build** com *Autoconnect Profiler* (File > Build Profiles > Development Build + Autoconnect Profiler).
2. No jogo, **F3** mostra FPS, tempo do quadro e o pior quadro dos últimos 2 s (só em Development Build e no Editor).
3. Quando travar, no **Profiler** clique no pico da linha de CPU e veja em *Hierarchy* o que mais gastou (ordenar por *Time ms*). Procure por `GC.Alloc` alto.
4. **Frame Debugger** (Window > Analysis): quantidade de draw calls e passes de sombra.
5. **Memory Profiler** (pacote): se o travamento piorar com o tempo, comparar dois snapshots.
