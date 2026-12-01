import { Component, computed, effect, input, output, signal } from '@angular/core';
import { BoardStore } from './board-store';
import { GameEntity } from '../../core/models';
import { POOL_ITEM_GROUPS, isBuildableItem } from '../../core/items';
import { BoardHover, POOL_UNIT_DND } from './board';

/**
 * Reusable unit/item/augment picker (extracted from the builder). Bound to a {@link BoardStore};
 * selecting a unit/item primes it for placement/attachment on that board, augments are added directly.
 * Units are grouped by cost (1→5); a champion tile can also be dragged straight onto a board hex.
 */
@Component({
  selector: 'app-pool',
  imports: [],
  templateUrl: './pool.html',
  styleUrl: './pool.scss',
})
export class Pool {
  readonly store = input.required<BoardStore>();
  /** Show a cost filter (1→5) above the champions. Off by default; opt-in for early boards. */
  readonly costFilter = input(false);
  /** Expose the augments tab. Off for the comp-guide builder (augments live in a dedicated tierlist). */
  readonly augments = input(true);
  readonly hover = output<BoardHover>();

  protected readonly filter = signal('');
  /** Selected cost when the cost filter is enabled, or null for "all costs". */
  protected readonly costSel = signal<number | null>(null);
  protected readonly costs = [1, 2, 3, 4, 5];

  constructor() {
    // If the augments tab is hidden while selected, fall back to units.
    effect(() => {
      if (!this.augments() && this.store().poolTab() === 'augments') this.store().poolTab.set('units');
    });
  }

  // Only buildable items are shown (complets/radiants/artefacts/emblèmes); components, support
  // and set-mechanic mods are excluded everywhere (passe 3, see core/items.ts).
  private static readonly ITEM_GROUPS = POOL_ITEM_GROUPS;
  private static readonly AUGMENT_TIERS: readonly [number, string][] = [
    [1, 'Argent'],
    [2, 'Or'],
    [3, 'Prismatique'],
  ];
  private static readonly UNIT_COSTS: readonly [number, string][] = [
    [1, '1 ⟡'],
    [2, '2 ⟡'],
    [3, '3 ⟡'],
    [4, '4 ⟡'],
    [5, '5 ⟡'],
  ];

  protected readonly pool = computed<GameEntity[]>(() => {
    const f = this.filter().toLowerCase().trim();
    const d = this.store().data();
    const tab = this.store().poolTab();
    let list =
      tab === 'units' ? (d?.units ?? []) : tab === 'items' ? (d?.items ?? []) : (d?.augments ?? []);
    if (tab === 'units' && this.costFilter() && this.costSel() !== null) {
      list = list.filter((e) => (e.cost ?? 0) === this.costSel());
    }
    return f ? list.filter((e) => e.name.toLowerCase().includes(f)) : list;
  });

  /** Pool split into labelled sections (items by category, augments by tier, units by cost 1→5). */
  protected readonly poolGroups = computed<{ label: string | null; entries: GameEntity[] }[]>(() => {
    const list = this.pool();
    switch (this.store().poolTab()) {
      case 'items':
        return Pool.ITEM_GROUPS.map(([key, label]) => ({
          label,
          entries: list.filter((e) => (e.category ?? 'other') === key),
        })).filter((g) => g.entries.length);
      case 'augments':
        return Pool.AUGMENT_TIERS.map(([tier, label]) => ({
          label,
          entries: list.filter((e) => e.tier === tier),
        })).filter((g) => g.entries.length);
      default:
        return Pool.UNIT_COSTS.map(([cost, label]) => ({
          label,
          entries: list.filter((e) => (e.cost ?? 0) === cost),
        })).filter((g) => g.entries.length);
    }
  });

  protected img(path?: string | null): string {
    return path ? `/images/${path}` : '';
  }

  protected onFilter(event: Event): void {
    this.filter.set((event.target as HTMLInputElement).value);
  }

  protected toggleCost(cost: number): void {
    this.costSel.update((c) => (c === cost ? null : cost));
  }

  /** Re-clicking a selected unit/item deselects it; augments are added directly (3 max). */
  protected pickFromPool(entity: GameEntity): void {
    const s = this.store();
    switch (s.poolTab()) {
      case 'units':
        s.selectedUnit.set(s.selectedUnit()?.ddragonId === entity.ddragonId ? null : entity);
        break;
      case 'items':
        s.selectedItem.set(s.selectedItem()?.ddragonId === entity.ddragonId ? null : entity);
        break;
      case 'augments':
        s.addAugment(entity.ddragonId);
        break;
    }
  }

  /** Start dragging a champion tile onto a board hex. */
  protected onUnitDragStart(entity: GameEntity, ev: DragEvent): void {
    if (this.store().poolTab() !== 'units' || !ev.dataTransfer) return;
    ev.dataTransfer.effectAllowed = 'copy';
    ev.dataTransfer.setData(POOL_UNIT_DND, entity.ddragonId);
    // Also prime the selection so a follow-up hex click works too.
    this.store().selectedUnit.set(entity);
  }

  protected isPoolActive(entity: GameEntity): boolean {
    const s = this.store();
    const tab = s.poolTab();
    if (tab === 'units') return s.selectedUnit()?.ddragonId === entity.ddragonId;
    if (tab === 'items') return s.selectedItem()?.ddragonId === entity.ddragonId;
    return false;
  }

  protected emitHover(event: MouseEvent, entity: GameEntity | undefined): void {
    this.hover.emit({ event, entity });
  }
}
