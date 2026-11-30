# Checklist de teste — OUT OF TIME

Tudo abaixo **compila e teve a lógica revisada**, mas **nada foi testado em Play** (o editor estava aberto e sem acesso remoto). Cada linha diz o que fazer e o que deve acontecer.

## Antes de testar (no Unity, uma vez)

1. **Ferramentas → Organizar hierarquia da cena** com a Principal aberta, depois **Ctrl+S**.
2. **Tools → OUT OF TIME → Otimizar (LOD + estático + occlusion)**, com a Principal aberta. Demora alguns minutos por causa do bake.
3. **File → Build Profiles:** marque **Development Build** para ter F3/F4 e os atalhos de debug.

## Atalhos de debug (só Editor e Development Build)

| Tecla | Faz |
|---|---|
| F3 | FPS, tempo de quadro e pior quadro dos últimos 2 s |
| F4 | Cone de visão, audição e estado do Enemy |
| F6 | Completa peças e fotos |
| F7 | Teleporta para a sala de montagem |
| F8 | Põe o Enemy 8 m atrás do jogador |
| F9 | Força a derrota (jumpscare) |
| F10 | Pula a intro |

## Por item

| # | Passos | Esperado |
|---|---|---|
| 2 | Trocar de cena pelo menu, pela pausa e pela derrota | Fade da imagem e do som; sem cliques duplos; sem flash |
| 12 | Menu → Jogar → slot vazio | Cutscene; a fita de carregamento só aparece se demorar mais de 0,8 s |
| 10 | Jogar 10 min com F3 ligado | Sem picos acima de 50 ms ao salvar ou abrir o visor |
| 4 | F8 e deixar o Enemy pegar, vindo de vários ângulos | Painel "tentar de novo" sempre reto, com fade |
| 15 | Ver a cutscene de abertura e a final em PT, EN e ES | Legenda gerada pelo jogo, no idioma escolhido, nada queimado no vídeo |
| 14 | Opções (menu: canto ou F2; pausa: Configurações) | Abas, mouse, teclado e controle; muda tamanho e fundo da legenda, daltonismo, tremor, glitch, grão, motion blur, balanço, volumes, troca de teclas com aviso de conflito |
| 17 | F5 e F9 durante o jogo | Nada acontece (o save antigo saiu) |
| 1 | Menu: Jogar → 3 fitas; continuar; novo jogo por cima; apagar | Mostra fotos, peças e data; pede confirmação; CONTINUAR carrega a mais recente |
| 1 | Menu na TV / 1280×720 | CONTINUAR, PLAY, CREDITS e QUIT não ficam em cima do rodapé |
| 3 | TAB fora e dentro do visor, na pausa, na montagem | Abre só no jogo normal, com animação e som de folhear |
| 9 | Álbum: lixeira, X, carimbo, Y/N | Carimbo "DESCARTAR?", a foto rasga ao confirmar; espaços vazios com "?" |
| 11 | Abrir o visor perto de um ponto de foto | Cantoneiras abertas com o motivo (MUITO LONGE, FALTA ZOOM...); fecham e ficam vermelhas com "✔ OK" quando está certo; ao fotografar, "LOCAL REGISTRADO" ou "FOTO RECUSADA: motivo" |
| — | Dar zoom na janela grande e fotografar o Miguel | Conquista "Olá, Miguel" |
| 16 | F4 | Cone branco, alcance da lanterna amarelo, linha verde, amarela ou vermelha |
| 18 | Clicar num armário ou mesa; entrar com e sem o Enemy vendo | Visão por frestas, som abafado; sem ser visto ele perde o rastro; visto, ele vem conferir e pode abrir |
| 19a | Ligar a lanterna no visor | Fala "Com a luz acesa ele vai me ver de longe..."; no F4 o cone amarelo cresce |
| 19b | G para arremessar | Barulho de metal; o Enemy vai até o ponto; contador ◆◆◇ |
| 19c | Opções → Jogo → Dificuldade | Muda velocidade, visão e audição na hora (ver no F4) |
| 7 | F6, F7, entregar as peças | Câmera própria mostra a garra; barra de progresso; segurar ESC pula; ESC não abre a pausa |
| 5 | Jogar parado, tirar foto ruim, encher o álbum, chegar perto do Enemy | O cientista comenta sem repetir e nunca durante perseguição; o player responde, cada vez mais irritado |
| 8 | Achar as 6 fitas VHS; V no álbum | A fita toca na TV; a lista mostra as encontradas; continua depois de salvar |
| 6 | Começar um jogo novo | Anos voltando com os registros das viagens; segurar ESC pula; FOV estreito e chegada |
| — | Urinar (U) no Enemy, na máquina de montagem e em outros lugares | Reações e falas próprias |
| 13 | Opções → Qualidade Baixa / Média / Alta | Muda o perfil do URP; Alta tem poeira no ar |
| 20 | Tools → OUT OF TIME → Auditoria de tradução; ligar a pseudo-localização e jogar | Lista o que falta; textos traduzidos aparecem entre [!! !!] |

## Modelo de relatório de bug

```
Título:
Item (número do checklist):
Passos para reproduzir:
1.
2.
O que aconteceu:
O que era esperado:
Idioma / dificuldade / qualidade:
Print ou vídeo:
Development Build? (S/N)  FPS no F3:
```
