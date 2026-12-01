import React from "react";
import { AbsoluteFill, Img, interpolate, Sequence, staticFile, useCurrentFrame, useVideoConfig } from "remotion";
import { loadFont } from "@remotion/fonts";
import { C, clamp, Dither, rnd, W, H } from "./px";

loadFont({ family: "VCR", url: staticFile("VCR_OSD_MONO.ttf") });

export const LORE_S = 55;

export const LORE_SCENES = {
  tape: { from: 0, to: 8 },
  chamber: { from: 8, to: 18 },
  pamplona: { from: 18, to: 28 },
  merge: { from: 28, to: 38 },
  eraser: { from: 38, to: 48 },
  proto: { from: 48, to: 55 },
} as const;

const s = (sec: number) => Math.round(sec * 30);

const Svg: React.FC<{ children: React.ReactNode }> = ({ children }) => (
  <svg width={W} height={H} viewBox={`0 0 ${W} ${H}`} shapeRendering="crispEdges" style={{ position: "absolute" }}>
    <Dither />
    {children}
  </svg>
);

const Osd: React.FC<{ text: string; x?: number; y?: number; color?: string; size?: number }> = ({ text, x = 24, y = 34, color = C.white, size = 18 }) => (
  <text x={x} y={y} fontFamily="VCR" fontSize={size} fill={color} style={{ letterSpacing: 1 }}>{text}</text>
);

const Person: React.FC<{ x: number; y: number; k?: number; coat?: string; shade?: string; faceless?: boolean; skin?: string; camera?: boolean }> = ({ x, y, k = 1, coat = C.beige, shade = C.beigeDark, faceless, skin = C.skin, camera }) => {
  const u = (n: number) => Math.round(n * k);
  return (
    <g transform={`translate(${Math.round(x)} ${Math.round(y)})`}>
      <rect x={u(-9)} y={u(-30)} width={u(8)} height={u(30)} fill={C.ink} />
      <rect x={u(1)} y={u(-30)} width={u(8)} height={u(30)} fill={C.ink} />
      <rect x={u(-14)} y={u(-74)} width={u(28)} height={u(46)} fill={coat} />
      <rect x={u(6)} y={u(-74)} width={u(8)} height={u(46)} fill={shade} />
      <rect x={u(-19)} y={u(-72)} width={u(6)} height={u(34)} fill={shade} />
      <rect x={u(13)} y={u(-72)} width={u(6)} height={u(34)} fill={shade} />
      <rect x={u(-9)} y={u(-96)} width={u(18)} height={u(22)} fill={faceless ? C.ink : skin} />
      {!faceless && <rect x={u(-9)} y={u(-98)} width={u(18)} height={u(6)} fill={C.hair} />}
      {!faceless && <rect x={u(-5)} y={u(-87)} width={u(3)} height={u(3)} fill={C.ink} />}
      {!faceless && <rect x={u(3)} y={u(-87)} width={u(3)} height={u(3)} fill={C.ink} />}
      {camera && <rect x={u(-8)} y={u(-66)} width={u(16)} height={u(10)} fill={C.metalDark} />}
      {camera && <rect x={u(-3)} y={u(-63)} width={u(6)} height={u(5)} fill={C.metalHi} />}
    </g>
  );
};

const Eraser: React.FC<{ x: number; y: number; k: number }> = ({ x, y, k }) => {
  const frame = useCurrentFrame();
  const j = Math.round((rnd(Math.floor(frame / 4)) - 0.5) * 4);
  return (
    <g>
      <g opacity={0.55}><Person x={x - 3 + j} y={y} k={k} coat={C.red} shade={C.red} faceless /></g>
      <g opacity={0.55}><Person x={x + 3 - j} y={y} k={k} coat={C.coldHi} shade={C.coldHi} faceless /></g>
      <Person x={x} y={y} k={k} coat="#141118" shade="#0c0a0e" faceless />
      <rect x={Math.round(x - 6 * k)} y={Math.round(y - 88 * k)} width={Math.max(2, Math.round(3 * k))} height={Math.max(2, Math.round(2 * k))} fill={C.white} opacity={0.7} />
      <rect x={Math.round(x + 3 * k)} y={Math.round(y - 88 * k)} width={Math.max(2, Math.round(3 * k))} height={Math.max(2, Math.round(2 * k))} fill={C.white} opacity={0.7} />
    </g>
  );
};

const Corridor: React.FC<{ dark?: number; flicker?: boolean }> = ({ dark = 0, flicker }) => {
  const frame = useCurrentFrame();
  const lampOn = !flicker || rnd(Math.floor(frame / 3)) > 0.18;
  return (
    <g>
      <rect width={W} height={H} fill={C.wall2} />
      <polygon points={`0,0 ${W},0 420,120 220,120`} fill={C.wallLine} />
      <polygon points={`0,${H} ${W},${H} 420,230 220,230`} fill={C.woodDark} />
      <polygon points={`0,0 220,120 220,230 0,${H}`} fill={C.wall} />
      <polygon points={`${W},0 420,120 420,230 ${W},${H}`} fill={C.wall} />
      <rect x={220} y={120} width={200} height={110} fill={C.ink} />
      {[0, 1, 2].map((i) => {
        const t = i / 3;
        const ly = Math.round(0 + t * 110), lw = Math.round(120 - t * 70);
        return <rect key={i} x={320 - lw / 2} y={ly + 6} width={lw} height={Math.max(2, Math.round(6 - t * 4))} fill={lampOn ? C.amberHi : C.amberLow} />;
      })}
      {[[40, 70, 60, 230], [120, 105, 40, 145]].map(([x, y, w, h], i) => (
        <g key={i}>
          <rect x={x} y={y} width={w} height={h} fill={C.woodDark} />
          <rect x={W - x - w} y={y} width={w} height={h} fill={C.woodDark} />
        </g>
      ))}
      {lampOn && <polygon points={`260,12 380,12 470,${H} 170,${H}`} fill="url(#d50amber)" opacity={0.12} />}
      {dark > 0 && <rect width={W} height={H} fill="#000" opacity={dark} />}
    </g>
  );
};

const TapeScene: React.FC = () => {
  const frame = useCurrentFrame();
  const slide = interpolate(frame, [s(0.6), s(2.8)], [220, 0], { ...clamp });
  const inside = frame > s(3.0);
  const screenOn = frame > s(5.0);
  const counter = Math.max(0, Math.floor((frame - s(5)) / 30));
  return (
    <Svg>
      {!screenOn && (
        <g>
          <rect width={W} height={H} fill={C.night} />
          <rect x={60} y={110} width={520} height={150} fill={C.metalDark} />
          <rect x={60} y={110} width={520} height={6} fill={C.metal} />
          <rect x={60} y={254} width={520} height={6} fill={C.ink} />
          <rect x={120} y={150} width={260} height={46} fill={C.ink} />
          <rect x={120} y={150} width={260} height={8} fill="#1d1d1d" />
          {!inside && (
            <g transform={`translate(0 ${Math.round(slide)})`}>
              <rect x={150} y={168} width={200} height={110} fill="#161616" />
              <rect x={180} y={186} width={140} height={34} fill={C.paper} />
              <rect x={186} y={194} width={80} height={4} fill={C.paperDark} />
              <rect x={186} y={204} width={110} height={4} fill={C.paperDark} />
              <rect x={190} y={236} width={34} height={22} fill="#2a2a2a" />
              <rect x={276} y={236} width={34} height={22} fill="#2a2a2a" />
            </g>
          )}
          <rect x={430} y={150} width={110} height={36} fill="#100808" />
          {inside && <text x={448} y={176} fontFamily="VCR" fontSize={20} fill={C.red}>PLAY</text>}
          {[0, 1, 2, 3].map((i) => <rect key={i} x={430 + i * 28} y={212} width={20} height={10} fill={C.metal} />)}
        </g>
      )}
      {screenOn && (
        <g>
          <rect width={W} height={H} fill="#0a1830" />
          <Osd text="PLAY ►" />
          <Osd text={`SP 0:00:${String(counter).padStart(2, "0")}`} x={W - 190} y={H - 24} />
          {frame < s(5.4) && <rect width={W} height={H} fill="url(#d50white)" opacity={0.25} />}
        </g>
      )}
    </Svg>
  );
};

const ChamberScene: React.FC = () => {
  const frame = useCurrentFrame();
  const per = s(1.3);
  const idx = Math.min(6, Math.floor(frame / per));
  const local = frame - idx * per;
  const flash = local > per - 8 && idx < 7;
  const gone = local > per - 4;
  return (
    <Svg>
      <rect width={W} height={H} fill={C.cold} />
      <rect y={250} width={W} height={110} fill={C.coldMid} />
      <rect x={70} y={40} width={90} height={170} fill={C.coldWall} />
      <rect x={480} y={40} width={90} height={170} fill={C.coldWall} />
      {[0, 1, 2, 3].map((i) => <rect key={i} x={84} y={60 + i * 36} width={62} height={20} fill={rnd(i + Math.floor(frame / 10)) > 0.4 ? C.phosDim : C.phosDark} />)}
      {[0, 1, 2, 3].map((i) => <rect key={i} x={494} y={60 + i * 36} width={62} height={20} fill={rnd(i + 7 + Math.floor(frame / 12)) > 0.5 ? C.phosDim : C.phosDark} />)}
      <ellipse cx={320} cy={262} rx={110} ry={22} fill={C.coldHi} />
      <ellipse cx={320} cy={258} rx={96} ry={16} fill={C.coldMid} />
      <rect x={200} y={40} width={10} height={220} fill={C.metalDark} />
      <rect x={430} y={40} width={10} height={220} fill={C.metalDark} />
      <rect x={200} y={34} width={240} height={12} fill={C.metalDark} />
      {!gone && <Person x={320} y={258} k={1.35} coat={idx === 3 ? C.beige : C.coatShade} shade={idx === 3 ? C.beigeDark : C.coatDark} />}
      {flash && <rect width={W} height={H} fill="url(#d50white)" opacity={0.7} />}
      <Osd text={`Nº ${idx + 1}`} x={W - 90} />
      <Osd text="2026" x={24} color={C.phos} />
    </Svg>
  );
};

const PamplonaScene: React.FC = () => {
  const frame = useCurrentFrame();
  const flashA = frame > s(2) && frame < s(2) + 4;
  const ghost = frame > s(4.6);
  const ghostX = interpolate(frame, [s(4.6), s(8)], [372, 356], clamp);
  const photo = frame > s(8.2);
  const shrink = interpolate(frame, [s(8.2), s(9.6)], [1, 0.62], clamp);
  const inner = (
    <g>
      <Corridor />
      <Person x={300} y={300} k={1.6} camera />
      {ghost && <Person x={ghostX} y={262} k={1.3} faceless />}
      {flashA && <rect width={W} height={H} fill="url(#d50white)" opacity={0.8} />}
    </g>
  );
  return (
    <Svg>
      {!photo && inner}
      {photo && (
        <g>
          <rect width={W} height={H} fill={C.ink} />
          <g transform={`translate(${W / 2} ${H / 2}) scale(${shrink}) rotate(-3) translate(${-W / 2} ${-H / 2})`}>
            <rect x={-14} y={-14} width={W + 28} height={H + 60} fill={C.paper} />
            {inner}
            <rect width={W} height={H} fill="url(#d50dark)" opacity={0.25} />
          </g>
        </g>
      )}
      <Osd text="1975" x={24} color={C.amberHi} />
    </Svg>
  );
};

const MergeScene: React.FC = () => {
  const frame = useCurrentFrame();
  const xs = [80, 160, 240, 320, 400, 480, 560];
  const fig = interpolate(frame, [s(4), s(9)], [0, 1], clamp);
  return (
    <Svg>
      <rect width={W} height={H} fill="#0d0c12" />
      <rect y={300} width={W} height={60} fill="#141219" />
      {xs.map((x, i) => {
        const start = s(0.6 + i * 0.5);
        const d = interpolate(frame, [start, start + s(2)], [0, 1], clamp);
        const pixels = [];
        for (let p = 0; p < 40; p++) {
          const px = x + (rnd(p + i * 50) - 0.5) * 34;
          const py = 300 - rnd(p * 3 + i) * 110;
          const tx = 320 + (rnd(p + 9) - 0.5) * 30, ty = 170 + (rnd(p + 4) - 0.5) * 120;
          const k = Math.max(0, Math.min(1, d * 1.4 - rnd(p + i * 7) * 0.4));
          if (k <= 0 || k >= 1) continue;
          pixels.push(<rect key={p} x={Math.round(px + (tx - px) * k)} y={Math.round(py + (ty - py) * k)} width={3} height={3} fill={i === 3 ? C.beige : C.coatShade} />);
        }
        return (
          <g key={i}>
            {d < 0.35 && <g opacity={1 - d / 0.35}><Person x={x} y={300} k={1.1} coat={i === 3 ? C.beige : C.coatShade} shade={i === 3 ? C.beigeDark : C.coatDark} /></g>}
            {pixels}
          </g>
        );
      })}
      {fig > 0 && (
        <g opacity={fig}>
          <Eraser x={320} y={300} k={2.0} />
        </g>
      )}
    </Svg>
  );
};

const EraserScene: React.FC = () => {
  const frame = useCurrentFrame();
  const walk = interpolate(frame, [0, s(6)], [0, 1], clamp);
  const k = 0.7 + walk * 1.7;
  const y = 232 + walk * 110;
  const bob = Math.round(Math.sin(frame / 5) * 2 * (1 - (frame > s(6) ? 1 : 0)));
  const staticBurst = frame > s(6.5) && rnd(Math.floor(frame / 2)) > 0.75;
  return (
    <Svg>
      <Corridor dark={0.35} flicker />
      <g transform={`translate(0 ${bob})`}>
        <Eraser x={320} y={y} k={k} />
      </g>
      {staticBurst && <rect width={W} height={H} fill="url(#d50white)" opacity={0.18} />}
      <Osd text="CAM 2" x={24} />
      <Osd text="REC ●" x={W - 110} color={C.red} />
    </Svg>
  );
};

const ProtoScene: React.FC = () => {
  const frame = useCurrentFrame();
  const glow = 0.5 + 0.5 * Math.sin(frame / 6);
  const stop = frame > s(4.6);
  return (
    <Svg>
      {!stop && (
        <g>
          <rect width={W} height={H} fill={C.wall2} />
          <rect y={240} width={W} height={120} fill={C.wood} />
          <rect y={240} width={W} height={6} fill={C.woodHi} />
          <polygon points={`250,0 390,0 470,240 170,240`} fill="url(#d50amber)" opacity={0.14} />
          <rect x={250} y={170} width={140} height={76} fill={C.beige} />
          <rect x={250} y={170} width={140} height={8} fill={C.beigeHi} />
          <rect x={250} y={238} width={140} height={8} fill={C.beigeDark} />
          <rect x={292} y={188} width={48} height={40} fill={C.metalDark} />
          <rect x={302} y={196} width={28} height={24} fill={C.ink} />
          <rect x={308} y={202} width={16} height={12} fill={C.amberHi} opacity={glow} />
          <rect x={360} y={186} width={18} height={10} fill={C.pcb} />
        </g>
      )}
      {stop && (
        <g>
          <rect width={W} height={H} fill="#0a1830" />
          <Osd text="STOP ■" />
        </g>
      )}
      {frame > s(6.4) && <rect width={W} height={H} fill="#000" />}
    </Svg>
  );
};

const Grain: React.FC = () => {
  const frame = useCurrentFrame();
  return <Img src={staticFile(`grain_${Math.floor(frame / 3) % 4}.png`)} style={{ position: "absolute", width: W, height: H, imageRendering: "pixelated", opacity: 0.8 }} />;
};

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
    </AbsoluteFill>
  );
};
