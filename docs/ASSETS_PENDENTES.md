# Assets que precisam ser feitos à mão

Tudo abaixo hoje funciona com uma versão procedural ou placeholder feita em código. Trocar pela arte final melhora o visual sem mexer na lógica.

## Arte

| O quê | Onde hoje | Sugestão |
|---|---|---|
| Fita VHS colecionável | Dois cubos (preto e etiqueta clara) em `VhsTape.cs` | Modelo low-poly de fita com etiqueta escrita à mão |
| TV do visualizador de fitas | Retângulo verde-escuro em `VhsTape.cs` (`VhsViewer`) | Sprite de TV de tubo em pixel art |
| Papel do álbum, cantoneiras, lixeira e carimbo | Texturas geradas em `AlbumFx.cs` | Sprites de papel envelhecido, cantoneiras, lixeira e carimbo em pixel art |
| Peça de metal arremessável | Cubo cinza em `NoiseThrower.cs` | Modelo de parafuso ou porca |
| Visão de dentro do armário e embaixo da mesa | Faixas pretas em `HidingSpot.cs` | Sprite de frestas de madeira |
| Ícone de mouse (interação) | `Resources/Icons/mouse_left_*.png` | Já está em pixel art; revisar a cor |
| Poeira no ar | Partículas quadradas em `AtmosphereFx.cs` | Textura de partícula suave |
| Título da cutscene "1975 · LABORATÓRIOS KODAK" | Queimado no vídeo (não é legenda) | Se quiser traduzir, tirar do Remotion e desenhar no jogo |

## Áudio

| O quê | Hoje | Sugestão |
|---|---|---|
| Voz do cientista | Bipes filtrados de rádio (`ScientistRadio.Voice`) | Dublagem por fala: o sistema de legendas aceita áudio por linha (pasta `Cutscene-Remotion/public/voz` para as cutscenes) |
| Reações do player | Só texto | Gravações curtas (suspiro, "eu sei", etc.) |
| Respiração escondido | Ruído filtrado (`HidingSpot.cs`) | Gravação real de respiração contida |
| Superaquecimento, câmera caindo, bateria | Sintetizados (`Resources/Sfx`) | Gravações reais, se as sintetizadas não convencerem |
| Folhear, rasgar e carimbo do álbum | Sintetizados em `AlbumFx.cs` | Foley de papel |
| Metal batendo (distração) | Sintetizado em `NoiseThrower.cs` | Foley de parafuso caindo |

## Mixer de áudio

O projeto não tem **AudioMixer**. Os canais (música, voz, ambiente) são aplicados direto nas fontes de som, e o volume geral fica no `AudioListener`. Para separar também os "efeitos", crie um AudioMixer com os grupos Music, Voice, Ambient e Sfx e ligue as fontes nele.
