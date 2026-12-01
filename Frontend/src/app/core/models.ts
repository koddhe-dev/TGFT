/** A synergy breakpoint: units needed and the tier style (1 bronze, 3 silver, 4 gold, 5 prismatic, 6 unique). */
export interface TraitThreshold {
  minUnits: number;
  style: number;
}

/** A cached game entity (unit / trait / item / augment) from the API. */
export interface GameEntity {
  /** Local DB id (units/items/augments; used by the comps hub). 0/undefined for traits. */
  id?: number;
  /** Canonical Riot apiName, e.g. "TFT17_Xayah" (see ADR 0003). */
  ddragonId: string;
  name: string;
  /** Champion cost (units only). */
  cost?: number | null;
  /** Path relative to the images root; null when no icon was available. */
  imagePath?: string | null;
  /** Trait names this unit belongs to (units only). */
  traits?: string[];
  /** Synergy breakpoints, lowest first (traits only). */
  thresholds?: TraitThreshold[] | null;
  /** Item bucket: component | craftable | radiant | artifact | emblem | support | other (items only). */
  category?: string | null;
  /** Augment tier: 1 silver, 2 gold, 3 prismatic (augments only). */
  tier?: number | null;
  /** Champion spell name (units only). */
  abilityName?: string | null;
  /** Cleaned champion spell text (units only). */
  abilityDesc?: string | null;
  /** Cleaned trait effect text (traits only). */
  description?: string | null;
}

/** User role, hierarchical: Admin > Contributeur > Membre. */
export type Role = 'Admin' | 'Contributeur' | 'Membre';

/** The signed-in user (from /api/auth/me). */
export interface CurrentUser {
  id: number;
  username: string;
  avatarUrl: string | null;
  role: Role;
}

/** A user row in the admin list (from /api/users). */
export interface UserRow extends CurrentUser {
  joinedAt: string;
  /** True when an Admin has revoked this user's access (migration 0012). */
  isBlocked: boolean;
}

/** Current-set game data served by the API. */
export interface GameData {
  /** DB id of the current game_version (needed by the comps hub). */
  gameVersionId: number;
  version: string;
  setLabel: string;
  units: GameEntity[];
  traits: GameEntity[];
  items: GameEntity[];
  augments: GameEntity[];
  /** Data lifecycle: 'live' or 'pbe_preview' (ADR 0012); null for legacy rows. */
  status?: string | null;
  /** True for a pre-release (PBE) preview — the UI can badge it. */
  provisional?: boolean;
}
