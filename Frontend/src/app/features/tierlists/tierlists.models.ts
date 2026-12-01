import { Tier } from '../comps/comps.models';

// ---- Read shapes (from the API) ---------------------------------------------

/** One augment classed in the group's tierlist. `rarity` (1 silver, 2 gold, 3 prismatic) is the
 *  Data Dragon rarity — a filter only, never the S/A/B/C/X rank. */
export interface AugmentTier {
  augmentId: number;
  ddragonId: string;
  name: string;
  imagePath: string | null;
  rarity: number | null;
  tier: Tier;
  sortOrder: number;
  note: string | null;
}

/** One item classed in a category's tierlist. `category` (craftable / emblem / artifact) routes it. */
export interface ItemTier {
  itemId: number;
  ddragonId: string;
  name: string;
  imagePath: string | null;
  category: string | null;
  tier: Tier;
  sortOrder: number;
  note: string | null;
}

// ---- Write payloads (replace-whole, like holdings) --------------------------

export interface AugmentTiersWrite {
  gameVersionId: number;
  augments: { augmentId: number; tier: Tier; sortOrder: number; note: string | null }[];
}

export interface ItemTiersWrite {
  gameVersionId: number;
  category: ItemTierCategory;
  items: { itemId: number; tier: Tier; sortOrder: number; note: string | null }[];
}

/** The three item sub-tabs (Data Dragon `item.category` values). */
export type ItemTierCategory = 'craftable' | 'emblem' | 'artifact';

/** Sub-tab label + underlying category, in display order. */
export const ITEM_TIER_TABS: readonly { key: ItemTierCategory; label: string }[] = [
  { key: 'craftable', label: 'Craftable' },
  { key: 'emblem', label: 'Emblème' },
  { key: 'artifact', label: 'Forgé' },
];

/** Augment rarity chips (Data Dragon rarity value → label), in display order. */
export const AUGMENT_RARITIES: readonly { value: number; label: string }[] = [
  { value: 1, label: 'Silver' },
  { value: 2, label: 'Gold' },
  { value: 3, label: 'Prismatic' },
];
