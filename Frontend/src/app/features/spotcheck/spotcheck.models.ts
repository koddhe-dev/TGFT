// Spotcheck — augment choice mini-game (ADR 0011). No is_correct: a spot has no single right answer.

/** The three TFT augment armories a spot can be about. */
export type Stage = '2-1' | '3-2' | '4-2';
export const STAGES: readonly Stage[] = ['2-1', '3-2', '4-2'];

/** One augment as a TFT choice card: icon + name + effect text. rarity tints the frame only. */
export interface SpotcheckAugment {
  augmentId: number;
  ddragonId: string;
  name: string;
  effectText: string | null;
  imagePath: string | null;
  rarity: number | null;
}

/** A proposed slot: the first-choice augment + its optional reroll (null = "reroll inconnu"). */
export interface SpotcheckSlot {
  slotIndex: number;
  first: SpotcheckAugment;
  second: SpotcheckAugment | null;
}

export interface SpotcheckListItem {
  id: number;
  stage: Stage;
  title: string | null;
  firstImagePath: string | null;
  attemptCount: number;
  played: boolean;
  createdAt: string;
  createdByName: string | null;
}

/** Playable view: images + stage + slots. No author pick / justifications until played. */
export interface SpotcheckDetail {
  id: number;
  gameVersionId: number;
  stage: Stage;
  title: string | null;
  prompt: string | null;
  images: string[];
  slots: SpotcheckSlot[];
  createdAt: string;
  createdByName: string | null;
  played: boolean;
  /** The caller's own attempt (when played) — so they can edit it. */
  myChosenAugmentId: number | null;
  myJustification: string | null;
  /** True when the caller authored this spot (may delete it). */
  isOwner: boolean;
}

/** One opinion: an augment pick + reasoning. The author's is flagged and shown first. */
export interface SpotcheckJustification {
  userName: string | null;
  isAuthor: boolean;
  chosenAugmentId: number;
  chosenName: string;
  chosenImagePath: string | null;
  justification: string;
  createdAt: string;
}

export interface SpotcheckJustifications {
  author: SpotcheckJustification;
  others: SpotcheckJustification[];
}

// ---- Write payloads ---------------------------------------------------------

export interface SpotcheckSlotWrite {
  slotIndex: number;
  firstAugmentId: number;
  secondAugmentId: number | null;
}

export interface SpotcheckWrite {
  gameVersionId: number;
  stage: Stage;
  title: string | null;
  prompt: string | null;
  imagePaths: string[];
  slots: SpotcheckSlotWrite[];
  authorPickAugmentId: number;
  authorJustification: string;
}

export interface SpotcheckAttemptWrite {
  chosenAugmentId: number;
  justification: string;
}

/** Stage label (identical to the value, kept as a helper for consistency with the tierlist tabs). */
export const STAGE_LABEL: Record<Stage, string> = { '2-1': 'Stage 2-1', '3-2': 'Stage 3-2', '4-2': 'Stage 4-2' };
