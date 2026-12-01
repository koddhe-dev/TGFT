import { computed, signal } from '@angular/core';
import { GameEntity } from '../../core/models';
import { GameDataStore } from '../../core/game-data-store';
import { BoardState, MAX_ITEMS_PER_UNIT, MAX_STAR, Placement, emptyBoard } from './board.model';

const MAX_AUGMENTS = 3;

export interface TraitCount {
  name: string;
  count: number;
  imagePath?: string | null;
  /** Tier style of the highest reached breakpoint (0 = inactive). */
  style: number;
  /** Units required for the next breakpoint, or null when maxed / no data. */
  next: number | null;
}

/**
 * Holds one board's state and all its mutations, resolving names/traits against the shared
 * {@link GameDataStore}. Deliberately free of URL/persistence concerns so it can back a builder,
 * a solo trainer board, or a 1v1 board. Not an Angular service: instantiate one per board
 * (a component may hold two — "mine" and "opponent").
 */
export class BoardStore {
  constructor(protected readonly gameData: GameDataStore) {}

  readonly board = signal<BoardState>(emptyBoard(0));
  readonly selectedUnit = signal<GameEntity | null>(null);
  readonly selectedItem = signal<GameEntity | null>(null);
  readonly selectedPos = signal<string | null>(null);
  readonly poolTab = signal<'units' | 'items' | 'augments'>('units');

  // Proxy game-data signals so a board-bound view needs only the BoardStore.
  readonly data = computed(() => this.gameData.data());
  readonly loading = computed(() => this.gameData.loading());
  readonly error = computed(() => this.gameData.error());

  readonly selectedPlacement = computed<Placement | null>(() => {
    const pos = this.selectedPos();
    return pos ? (this.board().placements.find((p) => p.pos === pos) ?? null) : null;
  });

  /** Active synergy counts (distinct units per trait), strongest first. */
  readonly traitCounts = computed<TraitCount[]>(() => {
    const units = this.gameData.unitsById();
    const byTrait = new Map<string, Set<string>>();
    for (const p of this.board().placements) {
      const unit = units.get(p.ddragonId);
      for (const trait of unit?.traits ?? []) {
        let set = byTrait.get(trait);
        if (!set) byTrait.set(trait, (set = new Set()));
        set.add(p.ddragonId);
      }
    }
    const traits = this.gameData.traitsByName();
    return [...byTrait.entries()]
      .map(([name, set]) => {
        const trait = traits.get(name);
        const count = set.size;
        const ths = [...(trait?.thresholds ?? [])].sort((a, b) => a.minUnits - b.minUnits);
        const style = ths.reduce((s, t) => (count >= t.minUnits ? t.style : s), 0);
        const next = ths.find((t) => t.minUnits > count)?.minUnits ?? null;
        return { name, count, imagePath: trait?.imagePath, style, next };
      })
      .sort((a, b) => Number(b.style > 0) - Number(a.style > 0) || b.count - a.count || a.name.localeCompare(b.name));
  });

  /** Replace the whole board (URL init, 1v1 sync, replay reset). */
  setBoard(state: BoardState): void {
    this.board.set(state);
  }

  // --- board mutations -------------------------------------------------------

  placeAt(pos: string): void {
    const unit = this.selectedUnit();
    if (!unit) return;
    this.placeUnitAt(pos, unit.ddragonId);
  }

  /** Place a specific unit at a hex (used by drag-and-drop from the palette). */
  placeUnitAt(pos: string, ddragonId: string): void {
    this.board.update((b) => {
      const placements = b.placements.filter((p) => p.pos !== pos);
      placements.push({ ddragonId, pos, star: 1, items: [] });
      return { ...b, placements };
    });
    this.selectedPos.set(pos);
  }

  removeAt(pos: string): void {
    this.board.update((b) => ({ ...b, placements: b.placements.filter((p) => p.pos !== pos) }));
    if (this.selectedPos() === pos) this.selectedPos.set(null);
  }

  /** Drag a placed unit to another hex: move onto an empty hex, swap with an occupied one. */
  movePlacement(from: string, to: string): void {
    if (from === to) return;
    this.board.update((b) => {
      const src = b.placements.find((p) => p.pos === from);
      if (!src) return b;
      const dst = b.placements.find((p) => p.pos === to);
      const placements = b.placements.map((p) => {
        if (p.pos === from) return { ...p, pos: to };
        if (dst && p.pos === to) return { ...p, pos: from };
        return p;
      });
      return { ...b, placements };
    });
    this.selectedPos.set(to);
  }

  /**
   * Click on a filled hex: attach the pending item once (then clear it and focus the unit), else
   * just focus the unit.
   */
  focusOrAttach(pos: string): void {
    const item = this.selectedItem();
    if (item) {
      this.attachItem(pos, item.ddragonId);
      this.selectedItem.set(null);
    }
    this.selectedPos.set(pos);
  }

  attachItem(pos: string, itemId: string): void {
    this.board.update((b) => ({
      ...b,
      placements: b.placements.map((p) =>
        p.pos === pos && p.items.length < MAX_ITEMS_PER_UNIT ? { ...p, items: [...p.items, itemId] } : p,
      ),
    }));
  }

  removeItem(pos: string, index: number): void {
    this.board.update((b) => ({
      ...b,
      placements: b.placements.map((p) =>
        p.pos === pos ? { ...p, items: p.items.filter((_, i) => i !== index) } : p,
      ),
    }));
  }

  addAugment(itemId: string): void {
    this.board.update((b) =>
      b.augments.length >= MAX_AUGMENTS || b.augments.includes(itemId)
        ? b
        : { ...b, augments: [...b.augments, itemId] },
    );
  }

  removeAugment(index: number): void {
    this.board.update((b) => ({ ...b, augments: b.augments.filter((_, i) => i !== index) }));
  }

  cycleStar(pos: string): void {
    this.board.update((b) => ({
      ...b,
      placements: b.placements.map((p) => (p.pos === pos ? { ...p, star: (p.star % MAX_STAR) + 1 } : p)),
    }));
  }

  setStar(pos: string, star: number): void {
    this.board.update((b) => ({
      ...b,
      placements: b.placements.map((p) => (p.pos === pos ? { ...p, star } : p)),
    }));
  }

  clear(): void {
    this.board.update((b) => ({ ...b, placements: [], augments: [] }));
  }

  placementAt(pos: string): Placement | undefined {
    return this.board().placements.find((p) => p.pos === pos);
  }

  unit(ddragonId: string): GameEntity | undefined {
    return this.gameData.unit(ddragonId);
  }
  item(ddragonId: string): GameEntity | undefined {
    return this.gameData.item(ddragonId);
  }
  augment(ddragonId: string): GameEntity | undefined {
    return this.gameData.augment(ddragonId);
  }
}
