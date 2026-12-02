import React from "react";
import { AbsoluteFill, Easing, Img, interpolate, Sequence, staticFile, useCurrentFrame, useVideoConfig } from "remotion";
import { loadFont } from "@remotion/fonts";
import { C, Camera, clamp, Dither, rnd, W, H } from "./px";
import { t as tr, trip, numero } from "./i18n";

loadFont({ family: "VCR", url: staticFile("VCR_OSD_MONO.ttf") });

// Cutscene da lore (fitas VHS). Arte própria desta cutscene; só o estilo (pixel art 640x360,
// paleta, pontilhado, fonte VCR, grão) é o mesmo da abertura.
// 55 s com os mesmos tempos da trilha (scripts/lore_score.py) e das legendas do jogo
// (CutsceneSubtitles, grupo "lore"), que entram por cima do vídeo.
export const LORE_S = 55;

export const LORE_SCENES = {
  tape: { from: 0, to: 8 },        // a fita digitalizada no PC
  chamber: { from: 8, to: 18 },    // sete viajantes entram no anel; os crachás perdem os nomes
  pamplona: { from: 18, to: 28 },  // pelo visor de alguém: Pamplona no arquivo de 1975
  merge: { from: 28, to: 38 },     // os retratos queimam no filme e se juntam
  eraser: { from: 38, to: 48 },    // câmera de teto, visão noturna
  proto: { from: 48, to: 55 },     // a planta do protótipo; o crachá do Pamplona volta
} as const;

const s = (sec: number) => Math.round(sec * 30);
const R = Math.round;

// ---------------------------------------------------------------- viajantes
type Traveler = { coat: string; coatDark: string; under: string; skin: string; skinDark: string; hair: string; style: "short" | "long" | "bald" | "cap"; mustache?: boolean; glasses?: boolean };

const T: Traveler[] = [
  { coat: "#6e7a86", coatDark: "#4c5560", under: "#2b2f36", skin: "#e2b08a", skinDark: "#b07d5c", hair: "#2a2018", style: "short" },
  { coat: "#3d5a80", coatDark: "#2a3f5c", under: "#d8d2c4", skin: "#c88a62", skinDark: "#9a6242", hair: "#1a1410", style: "cap" },
  { coat: "#7b6a3a", coatDark: "#57492a", under: "#3a2e22", skin: "#f0c8a4", skinDark: "#c49a78", hair: "#b88a4a", style: "long" },
  { coat: "#8a5a32", coatDark: "#623e22", under: "#e2d6b8", skin: "#d9a27a", skinDark: "#a8714e", hair: "#3a2414", style: "short", mustache: true }, // nº 4, Pamplona: veludo cotelê marrom, gola rolê
  { coat: "#5a2e4a", coatDark: "#3e1f33", under: "#2a2a2e", skin: "#8a5a3c", skinDark: "#643e28", hair: "#120c0a", style: "bald", glasses: true },
  { coat: "#3e6a52", coatDark: "#2a4a38", under: "#c9c2b0", skin: "#e8bc94", skinDark: "#b88a66", hair: "#6a3a20", style: "long", glasses: true },
  { coat: "#4a4440", coatDark: "#332f2c", under: "#8a2e2a", skin: "#b98060", skinDark: "#8a5a40", hair: "#4a4a4a", style: "short" },
];
const PAMPLONA = T[3];

// Busto (retrato de crachá / foto). Origem no centro da base dos ombros.
const Bust: React.FC<{ t: Traveler; x: number; y: number; k?: number; faceless?: boolean; erase?: number; look?: number }> = ({ t, x, y, k = 1, faceless, erase = 0, look = 0 }) => {
  const e = R(look * 1.5);
  return (
    <g transform={`translate(${R(x)} ${R(y)}) scale(${k})`}>
      <polygon points="-22,0 22,0 20,-14 12,-20 -12,-20 -20,-14" fill={t.coat} />
      <polygon points="8,0 22,0 20,-14 12,-20" fill={t.coatDark} />
      <polygon points="-6,-20 6,-20 4,-10 -4,-10" fill={t.under} />
      <rect x={-4} y={-25} width={8} height={6} fill={faceless ? "#0a0a0c" : t.skinDark} />
      <rect x={-9} y={-45} width={18} height={21} fill={faceless ? "#0a0a0c" : t.skin} />
      {!faceless && (
        <g>
          <rect x={4} y={-45} width={5} height={21} fill={t.skinDark} opacity={0.5} />
          {t.style === "short" && <><rect x={-10} y={-48} width={20} height={6} fill={t.hair} /><rect x={-10} y={-44} width={3} height={6} fill={t.hair} /></>}
          {t.style === "long" && <><rect x={-11} y={-49} width={22} height={7} fill={t.hair} /><rect x={-11} y={-44} width={4} height={16} fill={t.hair} /><rect x={7} y={-44} width={4} height={16} fill={t.hair} /></>}
          {t.style === "cap" && <><rect x={-11} y={-50} width={22} height={7} fill={C.red} /><rect x={-14} y={-44} width={12} height={2} fill={C.red} /></>}
          {t.style === "bald" && <rect x={-9} y={-46} width={18} height={2} fill={t.skinDark} />}
          {t.mustache && <><rect x={-10} y={-40} width={3} height={10} fill={t.hair} /><rect x={7} y={-40} width={3} height={10} fill={t.hair} /></>}
          <rect x={-6 + e} y={-37} width={3} height={3} fill={C.ink} /><rect x={3 + e} y={-37} width={3} height={3} fill={C.ink} />
          {t.glasses && <><rect x={-8} y={-39} width={7} height={6} fill="none" stroke={C.ink} strokeWidth={1} /><rect x={1} y={-39} width={7} height={6} fill="none" stroke={C.ink} strokeWidth={1} /></>}
          {t.mustache ? <rect x={-5} y={-30} width={10} height={3} fill={t.hair} /> : <rect x={-3} y={-29} width={6} height={1} fill={t.skinDark} />}
        </g>
      )}
      {faceless && [0, 1, 2, 3].map((i) => <rect key={i} x={-9 + R(rnd(i + x) * 12)} y={-43 + i * 5} width={6} height={1} fill="#3d5a63" opacity={0.7} />)}
      {erase > 0 && <rect x={-22} y={-50} width={44} height={50} fill={C.paper} opacity={erase} />}
    </g>
  );
};

// Viajante de lado, andando (ciclo de 2 poses). Pés em x,y; olha para a direita.
const Walker: React.FC<{ t: Traveler; x: number; y: number; k?: number; step: number; faceless?: boolean }> = ({ t, x, y, k = 1, step, faceless }) => {
  const a = step % 2 === 0;
  return (
    <g transform={`translate(${R(x)} ${R(y)}) scale(${k})`}>
      <polygon points={a ? "-4,-34 2,-34 8,0 2,0" : "-4,-34 2,-34 -4,0 -10,0"} fill={t.coatDark} />
      <polygon points={a ? "-2,-34 4,-34 -6,0 -12,0" : "-2,-34 4,-34 6,0 0,0"} fill="#1c1a1e" />
      <rect x={a ? -14 : -2} y={-2} width={9} height={3} fill={C.ink} /><rect x={a ? 0 : -12} y={-2} width={9} height={3} fill={C.ink} />
      <polygon points="-8,-70 8,-70 10,-30 -8,-30" fill={t.coat} />
      <rect x={4} y={-70} width={4} height={10} fill={t.under} />
      <polygon points={a ? "-2,-66 4,-66 10,-40 5,-38" : "-2,-66 4,-66 -6,-40 -11,-42"} fill={t.coatDark} />
      <rect x={a ? 6 : -11} y={a ? -40 : -42} width={5} height={5} fill={t.skin} />
      <rect x={-1} y={-75} width={6} height={6} fill={faceless ? "#0a0a0c" : t.skinDark} />
      <rect x={-6} y={-92} width={14} height={18} fill={faceless ? "#0a0a0c" : t.skin} />
      {!faceless && (
        <g>
          {t.style !== "bald" && <rect x={-7} y={-95} width={14} height={t.style === "long" ? 14 : 6} fill={t.style === "cap" ? C.red : t.hair} />}
          {t.style === "cap" && <rect x={5} y={-91} width={7} height={2} fill={C.red} />}
          <rect x={4} y={-85} width={2} height={2} fill={C.ink} />
          {t.mustache && <rect x={3} y={-79} width={5} height={2} fill={t.hair} />}
        </g>
      )}
    </g>
  );
};

const Osd: React.FC<{ text: string; x: number; y: number; color?: string; size?: number; o?: number }> = ({ text, x, y, color = C.white, size = 16, o = 1 }) => (
  <div style={{ position: "absolute", left: x, top: y, fontFamily: "VCR", fontSize: size, color, opacity: o, textShadow: "1px 1px 0 #000", whiteSpace: "nowrap" }}>{text}</div>
);

// ---------------------------------------------------------------- 0–8 s: a fita no PC
const TapeScene: React.FC = () => {
  const frame = useCurrentFrame();
  const lid = interpolate(frame, [s(0.7), s(1.0)], [0, 1], { ...clamp, easing: Easing.out(Easing.back(1.6)) });
  const lift = interpolate(frame, [s(1.1), s(2.5)], [0, 1], { ...clamp, easing: Easing.inOut(Easing.cubic) });
  const seated = frame >= s(2.6);
  const deckLid = seated ? interpolate(frame, [s(2.6), s(2.8)], [1, 0], clamp) : 1;
  const press = frame >= s(3.1) && frame < s(3.4);
  const front = frame >= s(4.4);
  if (!front) {
    // vista de cima da mesa: estojo, fita e um deck de carregar por cima
    const tx = R(170 + lift * 250), ty = R(190 - Math.sin(lift * Math.PI) * 40 - lift * 6);
    return (
      <svg width={W} height={H} shapeRendering="crispEdges" style={{ position: "absolute" }}>
        <Dither />
        <rect width={W} height={H} fill="#2b2220" />
        {Array.from({ length: 10 }, (_, i) => <rect key={i} y={i * 38} width={W} height={2} fill="#1d1715" />)}
        {Array.from({ length: 24 }, (_, i) => <rect key={i} x={R(rnd(i) * W)} y={R(rnd(i + 30) * H)} width={R(20 + rnd(i + 3) * 40)} height={1} fill="#3a2e2a" />)}
        <ellipse cx={320} cy={190} rx={300} ry={170} fill={C.coldHi} opacity={0.1} />
        {/* estojo da fita */}
        <rect x={96} y={120} width={150} height={150} fill="#141416" />
        <rect x={100} y={124} width={142} height={142} fill="#202024" />
        <rect x={108} y={140} width={126} height={40} fill={C.paper} />
        <text x={114} y={156} fontFamily="VCR" fontSize={12} fill={C.ink}>{tr("SEGURANÇA")}</text>
        <text x={114} y={172} fontFamily="VCR" fontSize={10} fill={C.red}>{tr("LAB · 2026 · Nº?")}</text>
        {/* tampa abrindo (encurta para cima) */}
        <rect x={96} y={R(120 - lid * 100)} width={150} height={R(150 * (1 - lid) + 8)} fill="#18181b" opacity={lid > 0 ? 1 : 0} />
        {/* deck de carregar por cima */}
        <rect x={360} y={110} width={200} height={170} fill={C.metal} />
        <rect x={360} y={110} width={200} height={6} fill={C.metalHi} />
        <rect x={372} y={128} width={130} height={92} fill="#121214" />
        {[0, 1, 2, 3, 4].map((i) => <rect key={i} x={374 + i * 26} y={238} width={22} height={press && i === 1 ? 8 : 14} fill={i === 1 ? "#d8d2c4" : C.metalDark} />)}
        <rect x={516} y={130} width={30} height={30} fill="#1c1c1e" />
        {Array.from({ length: 4 }, (_, i) => <rect key={i} x={520} y={134 + i * 7} width={22} height={2} fill="#2e2e30" />)}
        <rect x={522} y={240} width={8} height={8} fill={frame >= s(3.1) ? C.red : "#3a1a16"} />
        {/* fita */}
        {lid > 0.5 && (
          <g transform={`translate(${seated ? 437 : tx} ${seated ? 174 : ty}) rotate(${seated ? 0 : R((1 - lift) * -8)})`}>
            <rect x={-62} y={-38} width={124} height={76} fill="#0e0e10" />
            <rect x={-48} y={-30} width={96} height={20} fill={C.paper} />
            <text x={-44} y={-16} fontFamily="VCR" fontSize={10} fill={C.ink}>{tr("SEG LAB 2026")}</text>
            <rect x={-40} y={0} width={80} height={22} fill="#1c1c1e" />
            <rect x={-32} y={4} width={14} height={14} fill="#3a2a20" /><rect x={18} y={4} width={14} height={14} fill="#3a2a20" />
            <rect x={-26} y={10} width={2} height={2} fill={C.white} /><rect x={24} y={10} width={2} height={2} fill={C.white} />
          </g>
        )}
        {/* tampa do deck */}
        <rect x={366} y={R(124 + (1 - deckLid) * 0)} width={142} height={R(100 * (1 - deckLid))} fill={C.metalDark} />
        {/* dedo apertando PLAY */}
        {frame >= s(2.9) && frame < s(3.7) && (
          <g transform={`translate(0 ${press ? 0 : -10})`}>
            <rect x={398} y={256} width={18} height={60} fill="#c49a7c" /><rect x={398} y={256} width={18} height={6} fill="#e8d0bc" />
            <rect x={394} y={300} width={28} height={60} fill="#3d4b4f" />
          </g>
        )}
      </svg>
    );
  }
  // de frente: monitor de PC velho, webcam com fita adesiva, bilhetes
  const on = frame >= s(5.0);
  const counter = Math.max(0, Math.floor((frame - s(5)) / 30));
  return (
    <>
      <Camera end={s(8) - s(4.4)} shots={[{ from: 0, x0: 320, y0: 170, z0: 1.0, x1: 320, y1: 150, z1: 1.35 }]}>
        {() => {
          const fr = frame - s(4.4);
          return (
            <g>
              <rect x={-200} y={-100} width={1040} height={560} fill="#0f1416" />
              <rect x={-200} y={280} width={1040} height={200} fill="#1d1916" />
              <rect x={150} y={40} width={340} height={250} fill="#8d8c86" />
              <rect x={150} y={40} width={340} height={6} fill="#a8a7a0" />
              <rect x={170} y={58} width={300} height={200} fill="#101213" />
              {on ? (
                <g>
                  <rect x={176} y={64} width={288} height={188} fill="#0d2a66" />
                  <rect x={176} y={64 + ((fr * 4) % 188)} width={288} height={8} fill="#3a5a9a" opacity={0.55} />
                  {frame < s(5.4) && <rect x={176} y={64} width={288} height={188} fill="url(#d50white)" opacity={0.35} />}
                  <rect x={176} y={64} width={288} height={188} fill="url(#scan)" />
                </g>
              ) : <rect x={190} y={72} width={70} height={36} fill="#1c2022" />}
              <rect x={280} y={262} width={80} height={10} fill="#5a5954" />
              <rect x={220} y={290} width={200} height={22} fill="#77766f" />
              <rect x={300} y={22} width={40} height={20} fill="#2a2a2c" /><rect x={316} y={28} width={8} height={8} fill="#5a7a9a" />
              <rect x={296} y={30} width={48} height={4} fill="#c8c0a0" opacity={0.8} />
              <rect x={460} y={70} width={30} height={26} fill="#e8d86a" /><rect x={463} y={76} width={22} height={2} fill="#7a6a2a" />
              <rect x={150} y={180} width={28} height={24} fill="#e89aa0" />
              <rect x={466} y={250} width={8} height={4} fill={on ? C.phos : "#1a3a24"} />
            </g>
          );
        }}
      </Camera>
      {on && (
        <>
          <Osd text="PLAY ►" x={R(196 - (frame - s(4.4)) * 0.4)} y={R(80 - (frame - s(4.4)) * 0.3)} size={14} />
          <Osd text={`SP 0:00:${String(counter).padStart(2, "0")}`} x={R(360 + (frame - s(4.4)) * 0.5)} y={R(224 + (frame - s(4.4)) * 0.25)} size={11} />
        </>
      )}
    </>
  );
};

// ---------------------------------------------------------------- 8–18 s: o anel e os crachás
const Ring: React.FC<{ frame: number; pulse: number }> = ({ frame, pulse }) => (
  <g>
    {Array.from({ length: 24 }, (_, i) => {
      const a = (i / 24) * Math.PI * 2 + frame / 90;
      const cx = 300 + Math.cos(a) * 96, cy = 160 + Math.sin(a) * 96;
      return <rect key={i} x={R(cx - 7)} y={R(cy - 7)} width={14} height={14} fill={i % 3 === 0 ? C.copper : C.metalDark} />;
    })}
    {Array.from({ length: 12 }, (_, i) => {
      const a = (i / 12) * Math.PI * 2 - frame / 50;
      return <rect key={i} x={R(300 + Math.cos(a) * 80 - 2)} y={R(160 + Math.sin(a) * 80 - 2)} width={4} height={4} fill={rnd(i + Math.floor(frame / 6)) > 0.5 ? C.phos : C.phosDim} />;
    })}
    <circle cx={300} cy={160} r={74} fill={C.phos} opacity={0.04 + pulse * 0.4} />
    <rect x={292} y={256} width={16} height={20} fill={C.metalDark} />
  </g>
);

const Badge: React.FC<{ t: Traveler; x: number; y: number; n: number; scratch: number; faceBack?: number }> = ({ t, x, y, n, scratch, faceBack }) => (
  <g transform={`translate(${x} ${y}) rotate(${R((rnd(n) - 0.5) * 8)} 22 30)`}>
    <rect x={20} y={-6} width={4} height={8} fill={C.metalHi} />
    <rect width={44} height={62} fill={C.paper} />
    <rect x={3} y={3} width={38} height={36} fill="#3a3530" />
    <svg x={3} y={3} width={38} height={36} viewBox="-19 -40 38 36"><Bust t={t} x={0} y={0} k={0.85} faceless={faceBack !== undefined && faceBack < 1} /></svg>
    <text x={4} y={50} fontFamily="VCR" fontSize={8} fill={C.ink}>{numero(n)}</text>
    <rect x={4} y={53} width={36} height={4} fill={C.paperDark} />
    {scratch > 0 && <rect x={2} y={44} width={R(40 * scratch)} height={15} fill={C.ink} />}
  </g>
);

const ChamberScene: React.FC = () => {
  const frame = useCurrentFrame();
  const per = s(1.3);
  const zapAt = s(1.03);
  const idx = Math.min(6, Math.floor(frame / per));
  const local = frame - idx * per;
  const done = frame >= 7 * per;
  const zap = !done && local >= zapAt - 3 && local < zapAt + 5;
  const walkX = interpolate(local, [0, zapAt - 6], [60, 300], { ...clamp, easing: Easing.out(Easing.quad) });
  const pulled = !done && local >= zapAt;
  return (
    <>
      <Camera end={s(10)} shots={[
        { from: 0, x0: 320, y0: 180, z0: 1.0, x1: 330, y1: 178, z1: 1.06 },
        { from: 7 * per, x0: 520, y0: 120, z0: 1.9, x1: 520, y1: 122, z1: 2.15 },
      ]}>
        {() => (
          <g>
            <rect x={-200} y={-100} width={1040} height={560} fill="#151d22" />
            {Array.from({ length: 14 }, (_, i) => <rect key={i} x={-200 + i * 80} y={-100} width={40} height={376} fill="#18222a" />)}
            <rect x={-200} y={276} width={1040} height={200} fill="#20292e" />
            {Array.from({ length: 30 }, (_, i) => <rect key={i} x={-200 + i * 36} y={276} width={2} height={200} fill="#151d22" />)}
            <rect x={-200} y={274} width={1040} height={4} fill={C.coldHi} />
            <path d="M200 276 Q160 210 60 200" stroke="#0a0e10" strokeWidth={6} fill="none" />
            <path d="M400 276 Q430 230 460 230" stroke="#0a0e10" strokeWidth={6} fill="none" />
            <Ring frame={frame} pulse={zap ? 1 : 0} />
            {/* quadro de cortiça com os crachás */}
            <rect x={436} y={20} width={176} height={210} fill="#7a5a3a" />
            <rect x={440} y={24} width={168} height={202} fill="#a07a4e" />
            {Array.from({ length: 40 }, (_, i) => <rect key={i} x={442 + R(rnd(i) * 164)} y={26 + R(rnd(i + 9) * 196)} width={2} height={2} fill="#7a5a3a" />)}
            {T.map((t, i) => {
              const shown = frame >= i * per + 8;
              if (!shown) return null;
              const gone = frame >= i * per + zapAt + s(0.4);
              const sc = gone ? interpolate(frame, [i * per + zapAt + s(0.4), i * per + zapAt + s(0.9)], [0, 1], clamp) : 0;
              return <Badge key={i} t={t} n={i + 1} x={448 + (i % 3) * 54} y={36 + Math.floor(i / 3) * 68} scratch={done ? 1 : sc} />;
            })}
            {/* viajante entrando no anel */}
            {!done && !pulled && <Walker t={T[idx]} x={walkX} y={276} k={1.3} step={Math.floor(local / 5)} />}
            {pulled && local < zapAt + 10 && (
              <g>
                {Array.from({ length: 14 }, (_, i) => (
                  <rect key={i} x={R(300 + (rnd(i + idx * 9) - 0.5) * 28)} y={R(150 - (local - zapAt) * 4 + rnd(i) * 120)} width={2} height={R(10 + (local - zapAt) * 4)} fill={i % 2 ? T[idx].coat : T[idx].skin} />
                ))}
              </g>
            )}
            {zap && <rect x={-200} y={-100} width={1040} height={560} fill="url(#d50phos)" opacity={0.35} />}
          </g>
        )}
      </Camera>
      {!done && <Osd text={trip(idx + 1)} x={22} y={18} color={idx === 3 ? C.amberHi : C.white} />}
      <Osd text="2026" x={W - 80} y={18} color={C.phos} />
    </>
  );
};

// ---------------------------------------------------------------- 18–28 s: pelo visor de alguém
const Archive: React.FC<{ frame: number }> = ({ frame }) => (
  <g>
    <rect x={-200} y={-100} width={1040} height={560} fill="#2a1e14" />
    <rect x={-200} y={250} width={1040} height={200} fill="#3a2a1a" />
    {Array.from({ length: 12 }, (_, i) => <rect key={i} x={-200} y={250 + i * i * 2} width={1040} height={2} fill="#2a1e14" />)}
    {/* estantes de latas de filme */}
    {[[-40, 1], [140, 0.85], [420, 0.85], [600, 1]].map(([x, k], j) => (
      <g key={j}>
        <rect x={x} y={20} width={R(110 * k)} height={232} fill="#4a3624" />
        {[0, 1, 2, 3, 4].map((r) => (
          <g key={r}>
            <rect x={x} y={R(40 + r * 44)} width={R(110 * k)} height={4} fill="#2a1e14" />
            {Array.from({ length: 4 }, (_, i) => (
              <g key={i}>
                <rect x={R(x + 6 + i * 26 * k)} y={R(18 + r * 44)} width={R(22 * k)} height={22} fill={(i + r + j) % 3 === 0 ? "#6a6560" : "#8a8278"} />
                <rect x={R(x + 8 + i * 26 * k)} y={R(26 + r * 44)} width={R(18 * k)} height={4} fill={(i + r) % 2 ? C.amberLow : C.red} />
              </g>
            ))}
          </g>
        ))}
      </g>
    ))}
    {/* porta de vidro ao fundo: reflete quem fotografa */}
    <rect x={274} y={70} width={92} height={182} fill="#1c2226" />
    <rect x={278} y={74} width={84} height={174} fill="#2c3a40" />
    <rect x={318} y={74} width={4} height={174} fill="#1c2226" />
    <rect x={282} y={80} width={10} height={160} fill="#4a5a60" opacity={0.4} />
    {/* lâmpada pendente */}
    <rect x={318} y={-100} width={2} height={124} fill={C.ink} />
    <polygon points="306,24 332,24 340,36 298,36" fill="#3a3a30" />
    <polygon points="298,36 340,36 420,250 220,250" fill="url(#d50amber)" opacity={0.08 + (rnd(Math.floor(frame / 4)) > 0.9 ? 0.05 : 0)} />
  </g>
);

const PamplonaScene: React.FC = () => {
  const frame = useCurrentFrame();
  const click1 = frame >= s(2.0) && frame < s(2.0) + 4;       // 20.0 s
  const reveal = interpolate(frame, [s(4.6), s(6.0)], [0, 1], clamp); // 22.6 s
  const sheet = frame >= s(8.2);                                 // 26.2 s
  const walkX = interpolate(frame, [0, s(1.9)], [200, 260], clamp);
  const turned = frame >= s(2.2);
  const breathe = R(Math.sin(frame / 20));
  if (!sheet) {
    return (
      <>
        <Camera end={s(8.2)} shots={[
          { from: 0, x0: 300, y0: 160, z0: 1.15, x1: 290, y1: 158, z1: 1.2 },
          { from: s(2.2), x0: 300, y0: 150, z0: 1.5, x1: 312, y1: 146, z1: 1.9 },
        ]}>
          {() => (
            <g>
              <Archive frame={frame} />
              {/* reflexo no vidro: Pamplona sem rosto, com a câmera no rosto */}
              {reveal > 0 && (
                <g opacity={reveal * 0.75 * (rnd(Math.floor(frame / 2)) > 0.12 ? 1 : 0.4)}>
                  <Bust t={{ ...PAMPLONA, coat: "#5a4a3a", coatDark: "#3a2e24" }} x={320} y={212} k={1.5} faceless />
                  <rect x={304} y={134} width={30} height={18} fill="#1c1c1e" /><rect x={312} y={138} width={12} height={10} fill={C.brass} />
                </g>
              )}
              {turned
                ? <g transform={`translate(0 ${breathe})`}><Bust t={PAMPLONA} x={268} y={260} k={2.0} look={frame < s(4.6) ? 1 : -0.6} /></g>
                : <Walker t={PAMPLONA} x={walkX} y={252} k={1.6} step={Math.floor(frame / 6)} />}
            </g>
          )}
        </Camera>
        {/* visor de telêmetro: moldura arredondada, linhas de enquadramento, mancha de foco */}
        <svg width={W} height={H} shapeRendering="crispEdges" style={{ position: "absolute" }}>
          <defs>
            <mask id="vf"><rect width={W} height={H} fill="white" /><rect x={70} y={34} width={500} height={292} rx={40} fill="black" /></mask>
          </defs>
          <rect width={W} height={H} fill="#050405" mask="url(#vf)" />
          <rect x={120} y={70} width={400} height={2} fill={C.white} opacity={0.6} /><rect x={120} y={70} width={2} height={20} fill={C.white} opacity={0.6} />
          <rect x={518} y={70} width={2} height={20} fill={C.white} opacity={0.6} /><rect x={120} y={290} width={400} height={2} fill={C.white} opacity={0.6} />
          <rect x={120} y={272} width={2} height={20} fill={C.white} opacity={0.6} /><rect x={518} y={272} width={2} height={20} fill={C.white} opacity={0.6} />
          <rect x={300} y={160} width={40} height={30} fill={C.amberHi} opacity={0.12} />
          {click1 && <rect width={W} height={H} fill="#000" />}
        </svg>
        <Osd text={tr("1975 · ARQUIVO")} x={92} y={44} color={C.amberHi} size={13} />
        <Osd text={`${36 - Math.min(2, Math.floor(frame / s(2.1)))}`} x={530} y={302} color={C.amberHi} size={13} />
      </>
    );
  }
  // folha de contato no negatoscópio: a última foto mostra dois Pamplonas, um sem rosto
  const slide = interpolate(frame, [s(8.2), s(8.8)], [60, 0], { ...clamp, easing: Easing.out(Easing.cubic) });
  const loupe = interpolate(frame, [s(8.9), s(9.7)], [0, 1], { ...clamp, easing: Easing.inOut(Easing.cubic) });
  return (
    <svg width={W} height={H} shapeRendering="crispEdges" style={{ position: "absolute" }}>
      <Dither />
      <rect width={W} height={H} fill="#e8eef0" />
      <rect width={W} height={H} fill="url(#d50white)" opacity={0.3} />
      <g transform={`translate(0 ${R(slide)})`}>
        <rect x={40} y={110} width={560} height={130} fill="#2a1a10" />
        {Array.from({ length: 26 }, (_, i) => <g key={i}><rect x={48 + i * 21} y={116} width={10} height={8} fill="#e8eef0" /><rect x={48 + i * 21} y={226} width={10} height={8} fill="#e8eef0" /></g>)}
        {[0, 1, 2, 3].map((i) => (
          <g key={i}>
            <rect x={56 + i * 136} y={130} width={124} height={90} fill="#d8c8a8" />
            <rect x={60 + i * 136} y={134} width={116} height={82} fill="#6a5440" />
            <Bust t={PAMPLONA} x={100 + i * 136 + i * 6} y={216} k={1.0} look={i % 2 ? 1 : -1} />
            {i === 3 && <Bust t={{ ...PAMPLONA, coat: "#4a3a2a", coatDark: "#2e241a" }} x={150 + i * 136} y={216} k={1.0} faceless />}
            <text x={60 + i * 136} y={228} fontFamily="VCR" fontSize={8} fill="#e8c890">{`${33 + i}`}</text>
          </g>
        ))}
      </g>
      {loupe > 0 && (
        <g opacity={loupe}>
          <circle cx={530} cy={178} r={R(70 * loupe)} fill="none" stroke={C.ink} strokeWidth={8} />
          <rect x={R(530 + 46 * loupe)} y={R(178 + 46 * loupe)} width={14} height={50} fill={C.ink} transform={`rotate(-45 ${R(530 + 52 * loupe)} ${R(178 + 52 * loupe)})`} />
        </g>
      )}
      <text x={44} y={290} fontFamily="VCR" fontSize={16} fill="#2a1a10">{tr("Nº 4 · ROLO 2 · 1975")}</text>
    </svg>
  );
};

// ---------------------------------------------------------------- 28–38 s: os retratos queimam no filme
const MergeScene: React.FC = () => {
  const frame = useCurrentFrame();
  const scroll = R(frame * 2.2);
  const form = interpolate(frame, [s(4.4), s(8.8)], [0, 1], clamp);
  const impact = frame >= s(9) && frame < s(9) + 6;  // 37.0 s
  const burnAt = (i: number) => s(0.8 + i * 0.6);
  return (
    <svg width={W} height={H} shapeRendering="crispEdges" style={{ position: "absolute" }}>
      <Dither />
      <rect width={W} height={H} fill="#08070a" />
      {/* rolo de filme correndo na horizontal */}
      <g opacity={1 - form}>
        <rect y={110} width={W} height={140} fill="#1a120c" />
        {Array.from({ length: 34 }, (_, i) => {
          const x = ((i * 22 - scroll) % 748 + 748) % 748 - 54;
          return <g key={i}><rect x={x} y={116} width={11} height={8} fill="#08070a" /><rect x={x} y={236} width={11} height={8} fill="#08070a" /></g>;
        })}
        {T.map((t, i) => {
          const x = ((i * 110 + 60 - scroll) % 770 + 770) % 770 - 70;
          const burn = interpolate(frame, [burnAt(i), burnAt(i) + s(1.2)], [0, 1], clamp);
          return (
            <g key={i}>
              <rect x={x} y={130} width={96} height={100} fill="#d8c8a8" />
              <rect x={x + 4} y={134} width={88} height={92} fill="#4a3c30" />
              {burn < 1 && <svg x={x + 4} y={134} width={88} height={92} viewBox="-44 -92 88 92"><Bust t={t} x={0} y={0} k={1.6} /></svg>}
              {burn > 0 && (
                <g>
                  <circle cx={x + 48} cy={180} r={R(burn * 46)} fill="#f8f0d8" />
                  <circle cx={x + 48} cy={180} r={R(burn * 46)} fill="none" stroke={C.amber} strokeWidth={4} />
                  <circle cx={x + 48} cy={180} r={R(burn * 46) + 3} fill="none" stroke="#4a1a0a" strokeWidth={3} />
                </g>
              )}
              {burn > 0 && burn < 1 && Array.from({ length: 10 }, (_, p) => {
                const k = interpolate(frame, [burnAt(i) + p, burnAt(i) + p + s(1.6)], [0, 1], clamp);
                const bx = x + 48 + (rnd(p + i) - 0.5) * 60, by = 180 + (rnd(p * 3 + i) - 0.5) * 60;
                return <rect key={p} x={R(bx + (320 - bx) * k)} y={R(by + (230 - by) * k)} width={3} height={3} fill={p % 2 ? t.coat : t.skin} />;
              })}
            </g>
          );
        })}
      </g>
      {/* o que sobrou se junta: busto do Apagador */}
      {form > 0 && (
        <g opacity={form}>
          {T.map((t, i) => (
            <rect key={i} x={R(320 - 70 + (rnd(i + Math.floor(frame / 3)) - 0.5) * 8 * (1 - form))} y={R(330 - 150 * form + i * 12)} width={140} height={6} fill={t.coat} opacity={0.6} />
          ))}
          <g transform={`translate(320 ${R(360 + (1 - form) * 40)}) scale(3.6)`}>
            <polygon points="-22,0 22,0 20,-14 12,-20 -12,-20 -20,-14" fill="#141218" />
            <rect x={-4} y={-25} width={8} height={6} fill="#0a0a0c" />
            <rect x={-9} y={-45} width={18} height={21} fill="#0a0a0c" />
            <rect x={-6} y={-37} width={3} height={2} fill={C.white} /><rect x={3} y={-37} width={3} height={2} fill={C.white} />
          </g>
        </g>
      )}
      {impact && <rect width={W} height={H} fill="url(#d50white)" opacity={0.6} />}
    </svg>
  );
};

// ---------------------------------------------------------------- 38–48 s: câmera de teto, visão noturna
const NV = { bg: "#0c1a10", floor: "#16301c", line: "#1f4428", obj: "#2a5a34", hi: "#7dffa0" };

const EraserScene: React.FC = () => {
  const frame = useCurrentFrame();
  const walk = interpolate(frame, [s(0.2), s(6.2)], [0, 1], clamp);   // passos 38.2–44.2 s
  const x = R(320 + Math.sin(walk * 3) * 30 * (1 - walk));
  const y = R(330 - walk * 150);
  const step = Math.floor((frame - s(0.2)) / s(0.6));
  const lookUp = frame >= s(7.4);                                      // 45.4 s: olha para cima
  const burst = (frame >= s(6.6) && frame < s(7.1)) || (frame >= s(8.2) && frame < s(8.7)) || frame >= s(9.6);
  const time = `03:${String(14 + Math.floor(frame / 30)).padStart(2, "0")}`;
  return (
    <>
      <svg width={W} height={H} shapeRendering="crispEdges" style={{ position: "absolute" }}>
        <Dither />
        {!lookUp ? (
          <g>
            <rect width={W} height={H} fill={NV.bg} />
            {/* piso visto de cima com olho de peixe: ladrilhos curvos */}
            {Array.from({ length: 13 }, (_, i) => <ellipse key={i} cx={320} cy={180} rx={60 + i * 34} ry={40 + i * 24} fill="none" stroke={NV.line} strokeWidth={2} opacity={0.5} />)}
            {Array.from({ length: 16 }, (_, i) => {
              const a = (i / 16) * Math.PI * 2;
              return <line key={i} x1={320} y1={180} x2={R(320 + Math.cos(a) * 420)} y2={R(180 + Math.sin(a) * 300)} stroke={NV.line} strokeWidth={2} opacity={0.5} />;
            })}
            {/* mesas e cadeiras de cima */}
            {[[60, 60, 120, 60], [460, 70, 120, 56], [70, 250, 110, 60], [470, 250, 110, 64]].map(([bx, by, bw, bh], i) => (
              <g key={i}>
                <rect x={bx} y={by} width={bw} height={bh} fill={NV.obj} /><rect x={bx + 6} y={by + 6} width={bw - 12} height={bh - 12} fill={NV.floor} />
                <rect x={bx + bw / 2 - 12} y={by + bh + 6} width={24} height={20} fill={NV.obj} />
              </g>
            ))}
            {/* o Apagador visto de cima: uma pessoa feita de várias, andando para cima da tela */}
            <g transform={`translate(${x} ${y}) scale(2.2)`}>
              <ellipse cx={0} cy={8} rx={22} ry={10} fill="#000" opacity={0.45} />
              {/* silhuetas das pessoas apagadas, desencontradas */}
              {[[-5, 3], [6, -2], [-2, 6]].map(([gx, gy], i) => {
                const j = R((rnd(i * 13 + Math.floor(frame / 3)) - 0.5) * 4);
                return (
                  <g key={i} transform={`translate(${gx + j} ${gy})`} opacity={0.22}>
                    <ellipse cx={0} cy={0} rx={17} ry={7} fill={NV.hi} />
                    <circle cx={0} cy={-2} r={6} fill={NV.hi} />
                  </g>
                );
              })}
              {/* braços balançando no passo */}
              <ellipse cx={-17} cy={step % 2 ? -5 : 4} rx={4.5} ry={9} fill="#030603" /><ellipse cx={-17} cy={step % 2 ? -5 : 4} rx={3} ry={7.5} fill="#3f8a52" />
              <ellipse cx={17} cy={step % 2 ? 4 : -5} rx={4.5} ry={9} fill="#030603" /><ellipse cx={17} cy={step % 2 ? 4 : -5} rx={3} ry={7.5} fill="#3f8a52" />
              {/* pés */}
              <rect x={-8} y={step % 2 ? -14 : 6} width={5} height={7} fill="#030603" />
              <rect x={3} y={step % 2 ? 6 : -14} width={5} height={7} fill="#030603" />
              {/* ombros e cabeça */}
              <ellipse cx={0} cy={0} rx={16.5} ry={8} fill="#030603" />
              <ellipse cx={0} cy={0} rx={15} ry={6.5} fill="#4a9a5e" />
              <circle cx={0} cy={-1} r={7} fill="#030603" />
              <circle cx={0} cy={-1} r={5.6} fill={NV.hi} />
              <rect x={-3} y={-6} width={6} height={2} fill="#030603" opacity={0.5} />
              {/* a imagem "apaga" em listras por cima do corpo */}
              {T.map((t, i) => (
                <rect key={i} x={-15 + R((rnd(i + Math.floor(frame / 4)) - 0.5) * 5)} y={-7 + i * 2} width={30} height={1} fill="#030603" opacity={rnd(i * 3 + Math.floor(frame / 2)) > 0.55 ? 0.55 : 0} />
              ))}
            </g>
          </g>
        ) : (
          <g>
            {/* ele olha para a câmera do teto */}
            <rect width={W} height={H} fill={NV.bg} />
            {Array.from({ length: 13 }, (_, i) => <ellipse key={i} cx={320} cy={180} rx={60 + i * 34} ry={40 + i * 24} fill="none" stroke={NV.line} strokeWidth={2} opacity={0.4} />)}
            {/* close: o rosto vira para cima, encarando a lente */}
            <g transform={`translate(320 ${R(200 - interpolate(frame, [s(7.4), s(8)], [0, 30], clamp))})`}>
              {/* rostos fantasma atrás, tremendo */}
              {[[-26, 8], [24, -6]].map(([gx, gy], i) => (
                <ellipse key={i} cx={gx + R((rnd(i + Math.floor(frame / 3)) - 0.5) * 8)} cy={-30 + gy} rx={54} ry={70} fill={NV.hi} opacity={0.08} />
              ))}
              {/* ombros caídos */}
              <polygon points="-150,200 -84,70 84,70 150,200" fill="#081008" />
              {/* pescoço e cabeça */}
              <rect x={-24} y={30} width={48} height={50} fill="#050a05" />
              <ellipse cx={0} cy={-20} rx={56} ry={72} fill="#030603" />
              {/* olhos acesos no infravermelho */}
              <ellipse cx={-22} cy={-30} rx={11} ry={6} fill={NV.hi} />
              <ellipse cx={22} cy={-30} rx={11} ry={6} fill={NV.hi} />
              <rect x={-24} y={-32} width={5} height={4} fill="#fff" /><rect x={20} y={-32} width={5} height={4} fill="#fff" />
              {/* boca: só um risco escuro */}
              <rect x={-12} y={14} width={24} height={4} fill="#000" />
              {/* mãos subindo em direção à câmera */}
              <ellipse cx={-110} cy={R(150 - interpolate(frame, [s(7.6), s(8.6)], [0, 60], clamp))} rx={22} ry={30} fill="#050a05" />
              <ellipse cx={110} cy={R(150 - interpolate(frame, [s(7.8), s(8.8)], [0, 60], clamp))} rx={22} ry={30} fill="#050a05" />
              {/* a imagem dele "apaga" em listras */}
              {T.map((t, i) => (
                <rect key={i} x={-90 + R((rnd(i + Math.floor(frame / 3)) - 0.5) * 20)} y={-80 + i * 14} width={180} height={3} fill={NV.obj} opacity={rnd(i * 7 + Math.floor(frame / 2)) > 0.45 ? 0.6 : 0} />
              ))}
            </g>
          </g>
        )}
        {burst && Array.from({ length: 300 }, (_, i) => (
          <rect key={i} x={Math.floor(rnd(i + frame * 31) * W)} y={Math.floor(rnd(i * 7 + frame) * H)} width={4} height={2} fill={NV.hi} opacity={0.6} />
        ))}
        <rect width={W} height={H} fill="url(#scan)" />
        <rect width={W} height={H} fill="url(#d25dark)" opacity={0.25} />
      </svg>
      <Osd text={tr("CAM 5 · TETO · IR")} x={20} y={16} color={NV.hi} />
      <Osd text="● REC" x={W - 90} y={16} color={C.red} o={Math.floor(frame / 15) % 2 ? 1 : 0.3} />
      <Osd text={`30/11/2026 ${time}`} x={20} y={H - 30} size={14} color={NV.hi} />
    </>
  );
};

// ---------------------------------------------------------------- 48–55 s: a planta do protótipo; o Pamplona volta
const ProtoScene: React.FC = () => {
  const frame = useCurrentFrame();
  const stop = frame >= s(4.6);            // 52.6 s
  const draw = interpolate(frame, [0, s(3.4)], [0, 1], clamp);
  const face = interpolate(frame, [s(2.0), s(4.0)], [0, 1], clamp);
  if (stop) {
    return (
      <>
        <svg width={W} height={H} style={{ position: "absolute" }}>
          <rect width={W} height={H} fill={frame >= s(6.4) ? "#000" : "#0d2a66"} />
          {frame >= s(5) && frame < s(6.4) && Array.from({ length: 6 }, (_, i) => <rect key={i} y={(i * 60 + frame * 9) % H} width={W} height={6} fill="#3a5a9a" opacity={0.5} />)}
        </svg>
        {frame < s(6.4) && <><Osd text="STOP ■" x={24} y={20} /><Osd text="◄◄ REW" x={W - 120} y={20} o={frame >= s(5) ? 1 : 0} /></>}
      </>
    );
  }
  // linhas da planta (protótipo de 1975 visto como desenho técnico)
  const lines: [number, number, number, number][] = [
    [150, 120, 330, 120], [330, 120, 330, 230], [330, 230, 150, 230], [150, 230, 150, 120],
    [200, 100, 280, 100], [200, 100, 200, 120], [280, 100, 280, 120],
    [160, 140, 230, 140], [230, 140, 230, 210], [230, 210, 160, 210], [160, 210, 160, 140],
    [90, 150, 150, 150], [90, 150, 90, 200], [90, 200, 150, 200],
  ];
  const total = lines.length;
  return (
    <>
      <Camera end={s(4.6)} shots={[{ from: 0, x0: 330, y0: 180, z0: 1.0, x1: 470, y1: 190, z1: 1.55 }]}>
        {() => (
          <g>
            <rect x={-200} y={-100} width={1040} height={560} fill="#a07a4e" />
            {Array.from({ length: 60 }, (_, i) => <rect key={i} x={-200 + R(rnd(i) * 1040)} y={-100 + R(rnd(i + 9) * 560)} width={2} height={2} fill="#7a5a3a" />)}
            <rect x={60} y={70} width={360} height={220} fill="#1d3a6a" />
            {Array.from({ length: 18 }, (_, i) => <rect key={i} x={60 + i * 20} y={70} width={1} height={220} fill="#2a4a80" />)}
            {Array.from({ length: 11 }, (_, i) => <rect key={i} x={60} y={70 + i * 20} width={360} height={1} fill="#2a4a80" />)}
            {lines.map(([x1, y1, x2, y2], i) => {
              const k = Math.max(0, Math.min(1, draw * total - i));
              if (k <= 0) return null;
              return <line key={i} x1={x1} y1={y1} x2={R(x1 + (x2 - x1) * k)} y2={R(y1 + (y2 - y1) * k)} stroke={C.white} strokeWidth={2} />;
            })}
            {draw > 0.7 && <circle cx={370} cy={175} r={R(34 * Math.min(1, (draw - 0.7) / 0.3))} fill="none" stroke={C.white} strokeWidth={2} />}
            <text x={72} y={282} fontFamily="VCR" fontSize={12} fill={C.white} opacity={draw}>{tr("PROTÓTIPO · 1975")}</text>
            {T.filter((_, i) => i !== 3).map((t, j) => { const n = j < 3 ? j + 1 : j + 2; return <Badge key={n} t={t} n={n} x={430 + (j % 3) * 58} y={24 + Math.floor(j / 3) * 70} scratch={1} />; })}
            <g transform="translate(470 172) scale(1.5)">
              <rect x={20} y={-6} width={4} height={8} fill={C.metalHi} />
              <rect width={44} height={62} fill={C.paper} />
              <rect x={3} y={3} width={38} height={36} fill="#3a3530" />
              <svg x={3} y={3} width={38} height={36} viewBox="-19 -40 38 36"><Bust t={PAMPLONA} x={0} y={0} k={0.85} faceless={face < 0.5} /></svg>
              <rect x={3} y={3} width={38} height={36} fill={C.amberHi} opacity={0.25 * Math.sin(face * Math.PI)} />
              <text x={4} y={50} fontFamily="VCR" fontSize={8} fill={C.ink}>{tr("Nº4")}</text>
              <rect x={2} y={44} width={R(40 * (1 - face))} height={15} fill={C.ink} />
              {face > 0.6 && <text x={14} y={57} fontFamily="VCR" fontSize={7} fill={C.ink}>PAMPLONA</text>}
            </g>
          </g>
        )}
      </Camera>
    </>
  );
};

const Grain: React.FC = () => {
  const frame = useCurrentFrame();
  return <Img src={staticFile(`grain_${Math.floor(frame / 3) % 4}.png`)} style={{ position: "absolute", width: W, height: H, imageRendering: "pixelated" }} />;
};

const Vignette: React.FC = () => (
  <div style={{ position: "absolute", inset: 0, background: "radial-gradient(ellipse at center, transparent 55%, rgba(0,0,0,0.6) 100%)" }} />
);

export const Lore: React.FC = () => {
  const { fps } = useVideoConfig();
  const scene = (name: keyof typeof LORE_SCENES, el: React.ReactNode) => (
    <Sequence name={name} from={LORE_SCENES[name].from * fps} durationInFrames={(LORE_SCENES[name].to - LORE_SCENES[name].from) * fps}>{el}</Sequence>
  );
  return (
    <AbsoluteFill style={{ background: "#000", overflow: "hidden" }}>
      {scene("tape", <TapeScene />)}
      {scene("chamber", <ChamberScene />)}
      {scene("pamplona", <PamplonaScene />)}
      {scene("merge", <MergeScene />)}
      {scene("eraser", <EraserScene />)}
      {scene("proto", <ProtoScene />)}
      <Grain />
      <Vignette />
    </AbsoluteFill>
  );
};
