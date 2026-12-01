import { BoardState, Placement } from './board.model';

/**
 * URL codec for the board (ADR 0002), schema v1.
 *
 * Query params:
 *   b = "<set>.1~<unit>[~<unit>...]"   where unit = "<short>@<pos>[*star][+item...]"
 *   a = "<augShort>,<augShort>,..."     (optional)
 *
 * Tokens are "shorts" (canonical apiName minus the redundant set / item prefix). The
 * store resolves shorts back to real apiNames against the loaded game data, so decoding
 * is tolerant of ids that don't exist in the current set.
 */
export const SCHEMA_VERSION = 1;

/** Result carries shorts; the store expands them to canonical ids. */
export interface EncodedBoard {
  b: string;
  a?: string;
}

export function unitShort(ddragonId: string, setNumber: number): string {
  const prefix = `TFT${setNumber}_`;
  return ddragonId.startsWith(prefix) ? ddragonId.slice(prefix.length) : ddragonId;
}

export function itemShort(ddragonId: string): string {
  const i = ddragonId.indexOf('_Item_');
  return i >= 0 ? ddragonId.slice(i + '_Item_'.length) : ddragonId;
}

export function encodeBoard(state: BoardState): EncodedBoard {
  const segments = state.placements
    .filter((p) => p.pos)
    .map((p) => {
      let seg = `${unitShort(p.ddragonId, state.setNumber)}@${p.pos}`;
      if (p.star && p.star !== 1) seg += `*${p.star}`;
      for (const item of p.items) seg += `+${itemShort(item)}`;
      return seg;
    });

  const b = [`${state.setNumber}.${SCHEMA_VERSION}`, ...segments].join('~');
  const a = state.augments.length ? state.augments.map(itemShort).join(',') : undefined;
  return { b, a };
}

/** Raw (short-token) placement before the store resolves ids. */
export interface RawPlacement {
  unitShort: string;
  pos: string;
  star: number;
  itemShorts: string[];
}

export interface DecodedBoard {
  setNumber: number;
  placements: RawPlacement[];
  augmentShorts: string[];
  /** True when the schema/set token was valid and parseable. */
  ok: boolean;
}

export function decodeBoard(b: string | null | undefined, a: string | null | undefined): DecodedBoard | null {
  if (!b) return null;

  const parts = b.split('~');
  const header = parts.shift();
  if (!header) return null;

  const [setStr, schemaStr] = header.split('.');
  const setNumber = Number(setStr);
  const schema = Number(schemaStr);
  if (!Number.isFinite(setNumber) || schema !== SCHEMA_VERSION) {
    return { setNumber, placements: [], augmentShorts: [], ok: false };
  }

  const placements = parts
    .map(parseSegment)
    .filter((p): p is RawPlacement => p !== null);

  const augmentShorts = a ? a.split(',').filter(Boolean) : [];
  return { setNumber, placements, augmentShorts, ok: true };
}

function parseSegment(seg: string): RawPlacement | null {
  const plusParts = seg.split('+');
  const head = plusParts.shift();
  if (!head) return null;

  const atIndex = head.indexOf('@');
  if (atIndex < 0) return null;

  const unitShortToken = head.slice(0, atIndex);
  let rest = head.slice(atIndex + 1);

  let star = 1;
  const starIndex = rest.indexOf('*');
  if (starIndex >= 0) {
    star = Number(rest.slice(starIndex + 1)) || 1;
    rest = rest.slice(0, starIndex);
  }

  const pos = rest;
  if (!unitShortToken || !pos) return null;

  return { unitShort: unitShortToken, pos, star, itemShorts: plusParts.filter(Boolean) };
}

/** Re-export used by the store to rebuild a Placement from resolved ids. */
export function toPlacement(ddragonId: string, raw: RawPlacement, items: string[]): Placement {
  return { ddragonId, pos: raw.pos, star: raw.star, items };
}

/**
 * A solo scenario encodes BOTH boards in the URL (mine + opponent), so a single link reopens the
 * whole situation with no server state (Prompt n°2, Solo). "mine" reuses `b`/`a`; "opponent" uses
 * `eb`/`ea`.
 */
export interface EncodedScenario {
  b: string;
  a?: string;
  eb: string;
  ea?: string;
}

export function encodeScenario(mine: BoardState, opponent: BoardState): EncodedScenario {
  const m = encodeBoard(mine);
  const o = encodeBoard(opponent);
  return { b: m.b, a: m.a, eb: o.b, ea: o.a };
}
