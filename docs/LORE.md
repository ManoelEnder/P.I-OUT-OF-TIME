# Lore — "Os viajantes apagados" (opção 2)

## A história

Em 1975, num laboratório da Kodak, **Steven Sasson** monta o protótipo da primeira câmera digital: um sensor de 100×100 pontos que grava a foto em fita. Num dos testes, a imagem mostra uma silhueta que não estava na sala. Sasson anota como ruído.

Em 2026, o **cientista** do jogo (a voz do rádio) constrói uma máquina para voltar àquela noite, porque alguém destruiu o protótipo e o futuro perdeu décadas de avanços. Ele manda **viajantes**, um de cada vez. Nenhum volta. O nº 4 era o **Pamplona**.

Os viajantes que falham **não morrem: são apagados do tempo**. Ninguém lembra os nomes deles. O que sobra de cada um se junta numa coisa só, o **Apagador Temporal** (o Enemy). Ele não caça por fome: quer ser lembrado, e tudo o que é gravado ou fotografado chama a atenção dele. A silhueta no teste de 1975 era ele.

O jogador é o **viajante nº 8**. O cientista sabe de tudo isso e esconde até não aguentar mais. A esperança dele: se o protótipo for montado e a primeira foto digital gravada, cada instante volta a existir, e talvez os apagados (e o Pamplona) também. Por isso, na cutscene final, "nenhuma sombra na porta".

## Onde cada pedaço aparece

| Pedaço | Onde | Arquivo |
|---|---|---|
| Sasson e o protótipo de 1975 | Cutscene de abertura (legenda) e fita 1 | `CutsceneSubtitles.cs`, `VhsTape.cs` |
| "Se vir alguém nas gravações, preste atenção" | Fim da cutscene de abertura | `CutsceneSubtitles.cs` |
| Viagens anteriores (nº 1, nº 4 Pamplona, nº 7, nº 8 você) | Intro: o registro de viagens é apagado na tela; a chegada vira a primeira foto (100×100) com a silhueta "ruído" | `TimeTravelIntro.cs` |
| Primeira viagem, sinal perdido, ninguém lembra o nome | Fita 2 | `VhsTape.cs` |
| Pamplona fotografado por "ele mesmo sem rosto" | Fita 3 + fala do cientista "Devia ter mandado o Pamplona" | `VhsTape.cs`, `ScientistRadio.cs` |
| Figura de jaleco sem sombra | Fita 4 (câmera de segurança) | `VhsTape.cs` |
| Confissão: os apagados formam o Enemy | Fita 5 | `VhsTape.cs` |
| Esperança: montar o protótipo traz todos de volta | Fita 6 + cutscene final | `VhsTape.cs`, cutscene final |
| Insinuações do cientista | Falas de rádio do grupo `lore` (aparecem depois de 2 fitas) | `Resources/Barks/scientist_barks.json` |
| Miguel na janela grande (com zoom) | Conquista "Olá, Miguel" | `HiddenFigure.cs` |

## Fitas VHS (colecionáveis)

- **6 fitas** espalhadas pela cena Principal. As posições são sorteadas sempre iguais (semente 1975) a partir do NavMesh, a pelo menos 15 m uma da outra. Cada fita gira devagar e tem uma luz fraca.
- **Pegar:** clique (ícone de mouse). A fita só é guardada ("FITAS 3/6").
- **Assistir:** com as 6 fitas, clique no computador do ponto de foto `first_pc`. Toca a cutscene da lore (`Resources/Video/lore_cutscene.mp4`, 55 s, feita no Remotion: composição `LoreCutscene` em `Cutscene-Remotion/src/Lore.tsx`, trilha em `scripts/lore_score.py`). Legendas traduzidas e murmúrio vêm do jogo (`CutsceneSubtitles.cs`, grupo `lore`). ESC duas vezes pula. Pode ser revista no mesmo PC.
- **Save:** as fitas pegas ficam no slot (`tapes` no `progresso_N.json`).

Arte final pendente: o modelo da fita é procedural (ver `docs/ASSETS_PENDENTES.md`).
