import { Role } from '../../core/models';

export type Tier = 'S' | 'A' | 'B' | 'C' | 'X';
export const TIERS: Tier[] = ['S', 'A', 'B', 'C', 'X'];

// ---- Comp guide -------------------------------------------------------------

export interface CompListItem {
  id: number;
  name: string;
  tier: Tier;
  sortOrder: number;
  iconDdragonId: string | null;
  iconName: string | null;
  iconImagePath: string | null;
  unitCount: number;
  tags: string[];
}

export interface CompDetail {
  id: number;
  gameVersionId: number;
  name: string;
  tier: Tier;
  sortOrder: number;
  iconUnitId: number | null;
  iconDdragonId: string | null;
  iconImagePath: string | null;
  rationale: string | null;
  notes: string | null;
  tips: string | null;
  tags: string[];
  units: CompUnit[];
  itemTiers: CompItemTier[];
  augments: CompAugment[];
}

/** One item classed in the comp's own item tierlist (independent from BiS per carry). */
export interface CompItemTier {
  itemId: number;
  ddragonId: string;
  name: string;
  imagePath: string | null;
  tier: Tier;
  sortOrder: number;
}

export interface CompUnit {
  id: number;
  unitId: number;
  ddragonId: string;
  name: string;
  cost: number | null;
  imagePath: string | null;
  starLevel: number;
  isCarry: boolean;
  boardPos: string | null;
  items: CompItem[];
}

export interface CompItem {
  itemId: number;
  ddragonId: string;
  name: string;
  imagePath: string | null;
  priority: number;
}

export interface CompAugment {
  augmentId: number;
  ddragonId: string;
  name: string;
  imagePath: string | null;
  tier: Tier;
  sortOrder: number;
}

// ---- Write payloads ---------------------------------------------------------

export interface CompWrite {
  gameVersionId: number;
  name: string;
  tier: Tier;
  iconUnitId: number | null;
  rationale: string | null;
  notes: string | null;
  tips: string | null;
  tags: string[];
  units: CompUnitWrite[];
  itemTiers: CompItemTierWrite[];
  augments: CompAugmentWrite[];
}
export interface CompUnitWrite {
  unitId: number;
  starLevel: number;
  isCarry: boolean;
  boardPos: string | null;
  items: { itemId: number; priority: number }[];
}
export interface CompItemTierWrite {
  itemId: number;
  tier: Tier;
  sortOrder: number;
}
export interface CompAugmentWrite {
  augmentId: number;
  tier: Tier;
  sortOrder: number;
}
export interface CompOrder {
  id: number;
  tier: Tier;
  sortOrder: number;
}

// ---- Conditions -------------------------------------------------------------

export interface ConditionGroup {
  triggerItemId: number;
  triggerDdragonId: string;
  triggerName: string;
  triggerImagePath: string | null;
  comps: ConditionEntry[];
}
export interface ConditionEntry {
  id: number;
  compId: number;
  compName: string;
  compIconImagePath: string | null;
  contextualTier: Tier;
  note: string | null;
  sortOrder: number;
}
export interface ConditionWrite {
  gameVersionId: number;
  triggerItemId: number;
  compId: number;
  contextualTier: Tier;
  note: string | null;
  sortOrder: number;
}

// ---- Early game -------------------------------------------------------------

export interface EarlyBoard {
  id: number;
  gameVersionId: number;
  name: string;
  tier: Tier;
  note: string | null;
  sortOrder: number;
  units: EarlyUnit[];
  comps: EarlyCompLink[];
}
export interface EarlyUnit {
  unitId: number;
  ddragonId: string;
  name: string;
  imagePath: string | null;
  starLevel: number;
  boardPos: string | null;
}
export interface EarlyCompLink {
  compId: number;
  compName: string;
  compIconImagePath: string | null;
  compTier: Tier;
  importanceOrder: number;
}
export interface EarlyBoardWrite {
  gameVersionId: number;
  name: string;
  tier: Tier;
  note: string | null;
  units: { unitId: number; starLevel: number; boardPos: string | null }[];
  comps: { compId: number; importanceOrder: number }[];
}

// ---- Holdings ---------------------------------------------------------------

export interface Holding {
  unitId: number;
  ddragonId: string;
  name: string;
  imagePath: string | null;
  cost: number | null;
  tier: Tier;
  sortOrder: number;
  note: string | null;
}
export interface HoldingsWrite {
  gameVersionId: number;
  holdings: { unitId: number; tier: Tier; sortOrder: number; note: string | null }[];
}

/** True when the role may edit comps content (Admin or Contributeur). */
export function canEdit(role: Role | undefined): boolean {
  return role === 'Admin' || role === 'Contributeur';
}

/** Suggested playstyle tags (free vocabulary — extensible, reused later by filtering & the bot). */
export const PLAYSTYLE_TAGS: readonly string[] = [
  'fast 8',
  'comeback',
  'swing',
  'streak',
  'reroll',
  'tempo',
  'flex',
  'high-roll',
  'econ',
  'level 9',
];
