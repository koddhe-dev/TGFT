/** TFT board geometry: 7 columns (A–G) × 4 rows (1–4) = 28 hexes. */
export const BOARD_COLS = ['A', 'B', 'C', 'D', 'E', 'F', 'G'] as const;
export const BOARD_ROWS = [1, 2, 3, 4] as const;
export const MAX_STAR = 3;
export const MAX_ITEMS_PER_UNIT = 3;

/** A unit placed on a hex. */
export interface Placement {
  /** Canonical Riot apiName, e.g. "TFT17_Xayah". */
  ddragonId: string;
  /** Board position, e.g. "A1". */
  pos: string;
  /** 1..3. */
  star: number;
  /** Item ddragonIds (max 3). */
  items: string[];
}

/** Full board state — the single source encoded into the URL (ADR 0002). */
export interface BoardState {
  /** TFT set number, e.g. 17. Guards decoding across sets. */
  setNumber: number;
  placements: Placement[];
  /** Augment ddragonIds (max 3). */
  augments: string[];
}

export function emptyBoard(setNumber: number): BoardState {
  return { setNumber, placements: [], augments: [] };
}

export function allPositions(): string[] {
  return BOARD_ROWS.flatMap((r) => BOARD_COLS.map((c) => `${c}${r}`));
}
