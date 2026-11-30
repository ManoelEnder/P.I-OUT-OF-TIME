# Transições e telas de carregamento

Toda troca de cena passa por `LoadingScreen.Load(cena)` (`Assets/Scripts/Loading/LoadingScreen.cs`).
O objeto fica em `DontDestroyOnLoad` durante a troca e se destrói no fim.

## Como funciona

1. **Cortina:** a imagem escurece e o som abaixa juntos em 0,45 s. O tempo não é escalado, então funciona com o jogo pausado. A cortina bloqueia cliques enquanto está na tela, e um segundo `Load` durante a troca é ignorado.
2. **Carregamento assíncrono:** `LoadSceneAsync` com ativação manual.
3. **A fita de carregamento só aparece se demorar.** Se o carregamento passar de `LoadingScreen.ShowLoadingAfter` (0,8 s, configurável), a tela "CARREGANDO FITA" entra por cima da cortina e fica no mínimo 1,2 s, para não piscar. Se for rápido, o jogador só vê o fade.
4. **Saída:** espera dois quadros para a cena nova assentar, tira a fita (se apareceu), abre a cortina e devolve o volume escolhido nas configurações (`PlayerPrefs` `GameVolume`).

Sem flashes: só fades de opacidade, então respeita a fotossensibilidade.

## Decisão por ponto de troca

| De → Para | Onde é chamado | Decisão |
|---|---|---|
| TelaInicio → Menu | `StartScreenCrt`, `StartScreenHandler` | Só transição (cena leve) |
| Menu → IntroCutsceneVideo (PLAY) | `ChangeScene` | Só transição |
| IntroCutsceneVideo → Principal | `IntroVideoCutscene` (sai do preto, `fadeIn: false`) | Fita aparece se passar do limite (Principal é a cena pesada) |
| Menu → Principal (CONTINUAR) | `GameSave.ContinueGame` | Fita aparece se passar do limite |
| Principal → Menu (pausa) | `PauseMenu` | Só transição na prática (Menu é leve) |
| Derrota → Menu / recarregar | `DefeatController` | Recarregar só acontece se o renascimento falhar; aí a fita aparece se demorar |
| Principal → cena final | `MissionSystem` | Fita aparece se passar do limite |
| Créditos / Agradecimentos → Menu | `ThanksScreen` | Só transição |
| Cutscene antiga (IntroCutscene) → Principal | `IntroCutsceneDirector` | Fita aparece se passar do limite (cena fora da build) |
| Coletável antigo / narrativa antiga | `ColectableItem`, `CenaNarrativa` | Mesmo sistema (scripts legados, não estão na Principal) |

Não passa pelo sistema, de propósito: `PerfBenchmark` (ferramenta de medição, precisa de troca seca) e `IntroCutscenePlayTest` (teste de editor).

## Como ajustar

- Limite para a fita aparecer: `LoadingScreen.ShowLoadingAfter`.
- Duração do fade: `FadeTime` em `LoadingScreen.cs`.
