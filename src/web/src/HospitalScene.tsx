const grid = (columns: number, rows: number, x: number, y: number, dx: number, dy: number) =>
  Array.from({ length: columns * rows }, (_, i) => ({
    key: i, x: x + (i % columns) * dx, y: y + Math.floor(i / columns) * dy, lit: (i * 7) % 5 === 1,
  }))

function Tree({ x, size }: { x: number; size: number }) {
  return (
    <g transform={`translate(${x} 400) scale(${size})`}>
      <rect x="-3" y="-34" width="6" height="34" fill="#6b4f3a" />
      <circle cx="0" cy="-58" r="28" fill="#2f8f6b" />
      <circle cx="-9" cy="-66" r="15" fill="#46a980" />
    </g>
  )
}

/** Decorative drawing of the hospital. */
export function HospitalScene() {
  return (
    <svg className="scene" viewBox="0 0 640 430" aria-hidden="true">
      <circle cx="528" cy="92" r="44" fill="#ffb524" />
      <g fill="#fff">
        <path d="M40 118a20 20 0 0 1 20-20 28 28 0 0 1 53-6 22 22 0 0 1 21 26z" />
        <path d="M430 66a14 14 0 0 1 14-14 20 20 0 0 1 38-4 16 16 0 0 1 15 18z" />
      </g>
      <path d="M0 400V300h46v-34h52v52h40v-28h60v110zM470 400V286h50v-26h44v44h36v-20h40v116z" fill="#b5cff0" />

      {/* Side wing */}
      <rect x="392" y="206" width="164" height="194" fill="#f7fafe" />
      <rect x="392" y="198" width="164" height="10" fill="#1455c0" />
      {grid(4, 4, 410, 226, 35, 42).map((w) => (
        <rect key={w.key} x={w.x} y={w.y} width="22" height="26" fill={w.lit ? '#ffd987' : '#7fb0ea'} />
      ))}

      {/* Main tower */}
      <rect x="170" y="84" width="230" height="316" fill="#fff" />
      <rect x="170" y="84" width="34" height="316" fill="#1455c0" />
      <rect x="162" y="76" width="246" height="10" fill="#0e2340" />
      <rect x="262" y="26" width="50" height="50" rx="6" fill="#d8343f" />
      <path d="M281 35h12v10h10v12h-10v10h-12V57h-10V45h10z" fill="#fff" />
      {grid(5, 5, 220, 106, 35, 42).map((w) => (
        <rect key={w.key} x={w.x} y={w.y} width="24" height="28" fill={w.lit ? '#ffd987' : '#8fbcf0'} />
      ))}

      {/* Entrance */}
      <rect x="236" y="334" width="130" height="66" fill="#cfe1f7" />
      <path d="M301 340v60M268 340v60M334 340v60" stroke="#fff" strokeWidth="4" />
      <path d="M216 322h170v14H216z" fill="#0e2340" />
      <path d="M224 336h6v64h-6zM372 336h6v64h-6z" fill="#0e2340" />

      <Tree x={138} size={1.05} />
      <Tree x={90} size={0.8} />
      <Tree x={588} size={1.1} />
      <rect y="400" width="640" height="30" fill="#0e2340" />
      <path d="M0 415h640" stroke="#fff" strokeWidth="3" strokeDasharray="26 22" opacity=".45" />

      {/* Ambulance */}
      <g transform="translate(428 332)">
        <path d="M0 0h78v56H0z" fill="#fff" />
        <path d="M78 14h22l18 22v20H78z" fill="#fff" />
        <path d="M85 20h13l12 16H85z" fill="#7fb0ea" />
        <path d="M0 36h118v7H0z" fill="#d8343f" />
        <path d="M34 7h8v7h7v8h-7v7h-8v-7h-7v-8h7z" fill="#d8343f" />
        <rect x="60" y="-6" width="16" height="6" rx="2" fill="#1455c0" />
        <path d="M0 0h78v14h22l18 22v20H0z" fill="none" stroke="#0e2340" strokeWidth="2" />
        <g fill="#0e2340"><circle cx="24" cy="57" r="11" /><circle cx="94" cy="57" r="11" /></g>
        <g fill="#cfe1f7"><circle cx="24" cy="57" r="4" /><circle cx="94" cy="57" r="4" /></g>
      </g>
    </svg>
  )
}
