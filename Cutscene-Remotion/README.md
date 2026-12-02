# Cutscene de abertura (Remotion)

Vídeo em pixel art, 640x360 a 30 fps, com 1:09 de duração (sem a demonstração: o jogo ensina jogando; a fala do radar fica logo depois da gravação). A Unity toca esse vídeo na cena `IntroCutsceneVideo` e o amplia sem filtro.

- `src/timeline.ts`: tempos das cenas, legendas, efeitos sonoros e volume da trilha.
- `src/scenes/`: Flashback (1975 e sabotagem), Recording (pesquisador) e Demo (visor do jogo, desenhado).
- **Prévia:** `npm run dev` abre o Remotion Studio.
- **Dublagem:** salve `public/voz/voz_01.mp3` … `voz_18.mp3` (ElevenLabs). As falas entram sozinhas nos tempos de `LINES`.
- **Gerar o vídeo e atualizar o jogo:**

```
npx remotion render IntroCutscene out/intro.mp4 --codec=h264 --crf=20
npx remotion render IntroCutscene out/intro_en.mp4 --codec=h264 --crf=20 --props="{\"lang\":\"en\"}"
npx remotion render IntroCutscene out/intro_es.mp4 --codec=h264 --crf=20 --props="{\"lang\":\"es\"}"
```

**Antes de copiar para a Unity, converta para H.264 baseline com cor bt709** (senão a Unity avisa "Unexpected timestamp values" e "Color primaries 0 is unknown"):

```
ffmpeg -i out/intro.mp4 -vf "scale=in_range=full:out_range=tv,format=yuv420p,setparams=range=tv:color_primaries=bt709:color_trc=bt709:colorspace=bt709" -c:v libx264 -profile:v baseline -level 3.1 -preset slow -crf 20 -x264-params "colorprim=bt709:transfer=bt709:colormatrix=bt709" -c:a aac -b:a 160k -movflags +faststart "../PROJETO TORRADEIRA/Assets/Cutscene/Video/intro_remotion.mp4"
```

O português vai em `Assets/Cutscene/Video/intro_remotion.mp4`; inglês e espanhol em `Assets/Resources/Video/intro_en.mp4` e `intro_es.mp4`. As legendas do jogo ficam em `CutsceneSubtitles.cs` e seguem os tempos de `LINES_REAL` (`src/timeline.ts`).

## Cutscene final (`OutroCutscene`)

50 s, em `src/Outro.tsx`: as peças voltam a 1975, a montagem da abertura se repete e a linha do tempo se restaura. A Unity toca na cena `OutroCutsceneVideo` (depois da entrega no ponto de montagem) e segue para os créditos.

```
npx remotion render OutroCutscene out/outro.mp4 --codec=h264 --crf=20
copy out\outro.mp4 "..\PROJETO TORRADEIRA\Assets\Cutscene\Video\outro_remotion.mp4"
```
