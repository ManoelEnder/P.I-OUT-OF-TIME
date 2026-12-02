import { getInputProps } from "remotion";

// Texto desenhado dentro dos vídeos. Renderize com --props='{"lang":"en"}' (ou "es").
// O jogo escolhe o vídeo pelo idioma (Resources/Video/<nome>_<lang>.mp4).
const TABLE: Record<string, [string, string]> = {
  "Localize": ["Locate", "Localiza"],
  "> Fotografe": ["> Photograph", "> Fotografía"],
  "> Colete": ["> Collect", "> Recoge"],
  "Coletar peças": ["Collect parts", "Recoger piezas"],
  "Clique esquerdo": ["Left click", "Clic izquierdo"],
  "E para coletar": ["E to collect", "E para recoger"],
  "CALOR": ["HEAT", "CALOR"],
  "Feche o visor entre as buscas": ["Close the viewfinder between searches", "Cierra el visor entre búsquedas"],
  "Pilhas recarregam a bateria": ["Batteries recharge the camera", "Las pilas recargan la batería"],
  "Câmera perdida": ["Camera lost", "Cámara perdida"],
  "Outro ponto do laboratório": ["Somewhere else in the lab", "Otro punto del laboratorio"],
  "E para recuperar a camera": ["E to recover the camera", "E para recuperar la cámara"],
  "Câmera recuperada": ["Camera recovered", "Cámara recuperada"],
  "SEGURANÇA": ["SECURITY", "SEGURIDAD"],
  "LAB · 2026 · Nº?": ["LAB · 2026 · No.?", "LAB · 2026 · Nº?"],
  "SEG LAB 2026": ["SEC LAB 2026", "SEG LAB 2026"],
  "1975 · ARQUIVO": ["1975 · ARCHIVE", "1975 · ARCHIVO"],
  "Nº 4 · ROLO 2 · 1975": ["No. 4 · REEL 2 · 1975", "Nº 4 · ROLLO 2 · 1975"],
  "CAM 5 · TETO · IR": ["CAM 5 · CEILING · IR", "CAM 5 · TECHO · IR"],
  "PROTÓTIPO · 1975": ["PROTOTYPE · 1975", "PROTOTIPO · 1975"],
  "Nº4": ["No.4", "Nº4"],
  "1975 · LABORATÓRIOS KODAK": ["1975 · KODAK LABORATORIES", "1975 · LABORATORIOS KODAK"],
  "LINHA DO TEMPO RESTAURADA": ["TIMELINE RESTORED", "LÍNEA DEL TIEMPO RESTAURADA"],
  "Recupere as peças e reconstrua o protótipo": ["Recover the parts and rebuild the prototype", "Recupera las piezas y reconstruye el prototipo"],
};

export const LANG: "pt" | "en" | "es" = (() => {
  const l = (getInputProps() as { lang?: string }).lang;
  return l === "en" || l === "es" ? l : "pt";
})();

// textos montados com número
export const trip = (n: number): string =>
  LANG === "en" ? `TRIP No. ${n}` : LANG === "es" ? `VIAJE Nº ${n}` : `VIAGEM Nº ${n}`;
export const numero = (n: number): string => (LANG === "en" ? `No.${n}` : `Nº${n}`);

export const t = (pt: string): string => {
  if (LANG === "pt") return pt;
  const row = TABLE[pt];
  return row ? row[LANG === "en" ? 0 : 1] : pt;
};
