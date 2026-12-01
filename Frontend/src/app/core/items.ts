import { GameEntity } from './models';

/**
 * Item categories a contributor is allowed to pick or classify anywhere in the app
 * (team builder, in-guide item tierlist, condition triggers): completed items, radiants,
 * artifacts and emblems. Components (base items), support items and set-mechanic mods
 * ("other") are excluded everywhere — passe 3. Derived from `item.category` (set at sync).
 */
export const POOL_ITEM_GROUPS: readonly [string, string][] = [
  ['craftable', 'Complets'],
  ['radiant', 'Radiants'],
  ['artifact', 'Artefacts'],
  ['emblem', 'Emblèmes'],
];

const ALLOWED = new Set(POOL_ITEM_GROUPS.map(([key]) => key));

/** True for an item a contributor may build with / classify (excludes components, support, mods). */
export function isBuildableItem(e: GameEntity): boolean {
  return ALLOWED.has(e.category ?? 'other');
}
