# Dificuldade e equilíbrio do Enemy

A dificuldade fica em **Opções → Jogo → Dificuldade** e vale na hora. Os valores ficam em ScriptableObjects editáveis em `Assets/Resources/Difficulty/` (`Easy`, `Normal`, `Hard`, classe `DifficultyProfile`).

| Valor | Fácil | Normal | Difícil |
|---|---|---|---|
| Velocidade perseguindo | 4,0 | 4,6 | 5,3 |
| Velocidade vagando / procurando | 2,0 / 2,8 | 2,2 / 3,2 | 2,6 / 3,8 |
| Alcance da visão (m) | 12 | 16 | 20 |
| Ângulo da visão | 100° | 120° | 140° |
| Visão periférica (m) | 4,5 | 6 | 7,5 |
| Tempo para reagir ao te ver (s) | 0,45 | 0,25 | 0,15 |
| Tempo até te perder de vista (s) | 0,8 | 1,2 | 1,8 |
| Ouve andando / correndo (m) | 2 / 8 | 3 / 11 | 4 / 15 |
| Tempo procurando (s) | 6 | 8 | 12 |
| Chance de abrir o esconderijo se viu você entrar | 20% | 50% | 85% |
| Lanterna ligada multiplica o alcance da visão | ×1,3 | ×1,6 | ×1,9 |

O jogador anda a 3,5 e corre a 6 (com stamina). Em todas as dificuldades correr abre distância, e andar não.

## Esconderijos

- São criados sozinhos na cena Principal a partir dos móveis: armários (`closet`, `armario`, `wardrobe`, `locker`, `cabinet`, com mais de 1,5 m de altura) e mesas (`table`, `mesa`, `desk`, `bench`, `bancada`, entre 0,6 e 1,2 m de altura). No máximo 16.
- Entrar e sair: clique no móvel (aparece o ícone de mouse). Lá dentro o som fica abafado, a respiração fica baixa e a visão passa por frestas.
- **Se ele não viu você entrar, ele perde o rastro.** Se viu (estava te vendo ou te perseguindo a menos de 14 m), ele vai até o esconderijo, para e escuta 1,4 s, e abre com a chance da tabela. Se abrir, é derrota.
- Morrer ou renascer dentro do esconderijo solta o jogador do esconderijo antes de tudo.

## Barulho que distrai

- **G** (ou seta esquerda do controle): arremessa uma peça de metal. Ao bater em algo, faz barulho num raio de 16 m e o Enemy vai investigar o ponto, exceto se estiver perseguindo ou fugindo.
- 3 cargas; 1 volta a cada 40 s; espera de 1,2 s entre arremessos. Ajustável em `NoiseThrower` (`MaxCharges`, `RechargeSeconds`, `Cooldown`, `NoiseRadius`).

## Debug (só Editor e Development Build)

- **F4** mostra o cone de visão (branco), o alcance extra com a lanterna (amarelo), a visão periférica (azul), o "sentir de perto" (vermelho) e a audição andando e correndo (ciano e azul).
- A linha até o jogador fica verde quando ele não vê, amarela quando está suspeitando e vermelha quando está vendo ou perseguindo.
- No canto aparecem o estado da IA, a suspeita em %, se o jogador está escondido e o alcance atual da visão.
- **F3** mostra FPS e tempo de quadro.
