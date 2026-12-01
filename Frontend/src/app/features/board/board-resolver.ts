import { GameDataStore } from '../../core/game-data-store';
import { BoardState, Placement, emptyBoard } from './board.model';
import { DecodedBoard, RawPlacement, decodeBoard } from './board-url-codec';

/**
 * Resolves a decoded board (short tokens) into a full {@link BoardState} against the loaded game
 * data. Tolerant: units/items that can't be resolved are dropped rather than failing the board.
 * Shared by the builder and the solo trainer (ADR 0002).
 */
export function resolveBoard(decoded: DecodedBoard | null, gameData: GameDataStore, setNumber: number): BoardState {
  if (!decoded || !decoded.ok) return emptyBoard(setNumber);

  const placements = decoded.placements
    .map((raw) => resolvePlacement(raw, gameData, setNumber))
    .filter((p): p is Placement => p !== null);
  const augments = decoded.augmentShorts
    .map((s) => resolveItem(s, gameData))
    .filter((id): id is string => id !== null);

  return { setNumber, placements, augments };
}

/** Convenience: decode + resolve one board from its `b`/`a` query params. */
export function boardFromParams(
  b: string | null | undefined,
  a: string | null | undefined,
  gameData: GameDataStore,
  setNumber: number,
): BoardState {
  return resolveBoard(decodeBoard(b, a), gameData, setNumber);
}

function resolvePlacement(raw: RawPlacement, gameData: GameDataStore, setNumber: number): Placement | null {
  const ddragonId = resolveUnit(raw.unitShort, gameData, setNumber);
  if (!ddragonId) return null;
  const items = raw.itemShorts.map((s) => resolveItem(s, gameData)).filter((id): id is string => id !== null);
  return { ddragonId, pos: raw.pos, star: raw.star, items };
}

function resolveUnit(short: string, gameData: GameDataStore, setNumber: number): string | null {
  const units = gameData.unitsById();
  const guess = `TFT${setNumber}_${short}`;
  if (units.has(guess)) return guess;
  for (const id of units.keys()) {
    if (id === short || id.endsWith(`_${short}`)) return id;
  }
  return null;
}

function resolveItem(short: string, gameData: GameDataStore): string | null {
  for (const id of gameData.itemsById().keys()) {
    if (id === short || id.endsWith(`_Item_${short}`) || id.endsWith(short)) return id;
  }
  return null;
}
