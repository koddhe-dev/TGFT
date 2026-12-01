import { Component, computed, inject, input, model, signal } from '@angular/core';
import { GameDataStore } from '../../core/game-data-store';
import { GameEntity } from '../../core/models';
import { imageUrl } from '../../core/image-url';
import { POOL_ITEM_GROUPS } from '../../core/items';
import { Tier, TIERS } from './comps.models';

/** One entity classed into a tier (item or augment), ordered within its tier. */
export interface TierAssign {
  ddragonId: string;
  tier: Tier;
  sortOrder: number;
}

type Kind = 'item' | 'augment';

/**
 * Reusable drag-and-drop tierlist over a set of game entities (items or augments). The palette below
 * lists the not-yet-classed candidates (grouped + searchable); drag a tile onto a tier row to class
 * it, drag a chip between rows to re-tier, drag it out (or use ✕) to remove. Two-way bound via
 * `[(value)]`. Used by the comp guide builder for its item & augment tierlists (ADR 0008).
 */
@Component({
  selector: 'app-tiertray',
  imports: [],
  templateUrl: './comp-tiertray.html',
  styleUrl: './comp-tiertray.scss',
})
export class CompTiertray {
  private readonly gameData = inject(GameDataStore);

  readonly kind = input.required<Kind>();
  readonly heading = input('');
  readonly value = model<TierAssign[]>([]);
  /** Read-only hides the palette and drag handles (Membre). Editing = Admin/Contributeur. */
  readonly editable = input(true);
  /** 'stack' = palette under the rows (default, comp editor). 'split' = palette to the right (wide pages). */
  readonly layout = input<'stack' | 'split'>('stack');
  /** Per-tier label overrides (e.g. { X: 'D' }). Falls back to the tier letter. Storage stays the ENUM value. */
  readonly labels = input<Partial<Record<Tier, string>>>({});
  /** Show each entity's name under its icon (used by the augment tierlist). */
  readonly showNames = input(false);

  protected tierLabel(t: Tier): string {
    return this.labels()[t] ?? t;
  }
  /**
   * Optional display filter (e.g. augment rarity chips, item category sub-tab). Hides non-matching
   * candidates from the palette AND already-classed chips from the rows, without declassing them.
   */
  readonly visible = input<((e: GameEntity) => boolean) | null>(null);

  protected readonly tiers = TIERS;
  protected readonly filter = signal('');
  protected readonly dragId = signal<string | null>(null);
  private droppedOnRow = false;

  protected readonly img = imageUrl;

  // Buildable items only (complets/radiants/artefacts/emblèmes) — see core/items.ts.
  private static readonly ITEM_GROUPS = POOL_ITEM_GROUPS;
  private static readonly AUGMENT_TIERS: readonly [number, string][] = [
    [1, 'Argent'],
    [2, 'Or'],
    [3, 'Prismatique'],
  ];

  /** All candidates for this kind, indexed by ddragonId for chip resolution. */
  private readonly all = computed<GameEntity[]>(() =>
    this.kind() === 'item' ? (this.gameData.data()?.items ?? []) : (this.gameData.data()?.augments ?? []),
  );
  private readonly byId = computed(() => new Map(this.all().map((e) => [e.ddragonId, e])));
  private readonly assignedIds = computed(() => new Set(this.value().map((a) => a.ddragonId)));

  /** Assignments grouped by tier and ordered, resolved to their entity. */
  protected readonly rows = computed<Record<Tier, { assign: TierAssign; entity: GameEntity | undefined }[]>>(() => {
    const grouped = { S: [], A: [], B: [], C: [], X: [] } as Record<
      Tier,
      { assign: TierAssign; entity: GameEntity | undefined }[]
    >;
    const map = this.byId();
    const vis = this.visible();
    for (const a of this.value()) {
      const entity = map.get(a.ddragonId);
      if (vis && entity && !vis(entity)) continue; // filtered out (hidden, not declassed)
      grouped[a.tier]?.push({ assign: a, entity });
    }
    for (const t of TIERS) grouped[t].sort((x, y) => x.assign.sortOrder - y.assign.sortOrder);
    return grouped;
  });

  /** Palette of not-yet-classed candidates, grouped (items by category, augments by tier), searched. */
  protected readonly paletteGroups = computed<{ label: string; entries: GameEntity[] }[]>(() => {
    const f = this.filter().toLowerCase().trim();
    const assigned = this.assignedIds();
    const vis = this.visible();
    const list = this.all().filter(
      (e) => !assigned.has(e.ddragonId) && (!vis || vis(e)) && (!f || e.name.toLowerCase().includes(f)),
    );
    if (this.kind() === 'item') {
      return CompTiertray.ITEM_GROUPS.map(([key, label]) => ({
        label,
        entries: list.filter((e) => (e.category ?? 'other') === key),
      })).filter((g) => g.entries.length);
    }
    return CompTiertray.AUGMENT_TIERS.map(([tier, label]) => ({
      label,
      entries: list.filter((e) => e.tier === tier),
    })).filter((g) => g.entries.length);
  });

  protected onFilter(e: Event): void {
    this.filter.set((e.target as HTMLInputElement).value);
  }

  // --- drag & drop -----------------------------------------------------------

  protected onDragStart(ddragonId: string): void {
    this.dragId.set(ddragonId);
    this.droppedOnRow = false;
  }

  protected onRowDrop(tier: Tier): void {
    this.droppedOnRow = true;
    const id = this.dragId();
    if (id) this.setTier(id, tier);
    this.dragId.set(null);
  }

  /** Dragged out of every tier row: remove it from the tierlist. */
  protected onDragEnd(): void {
    const id = this.dragId();
    if (id && !this.droppedOnRow) this.remove(id);
    this.dragId.set(null);
  }

  protected remove(ddragonId: string): void {
    this.commit(this.value().filter((a) => a.ddragonId !== ddragonId));
  }

  /** (Re)assign an entity to a tier, appended at the end of that tier. */
  private setTier(ddragonId: string, tier: Tier): void {
    const kept = this.value().filter((a) => a.ddragonId !== ddragonId);
    this.commit([...kept, { ddragonId, tier, sortOrder: Number.MAX_SAFE_INTEGER }]);
  }

  /** Reindex sort_order within each tier following current array order, then publish. */
  private commit(list: TierAssign[]): void {
    const per = new Map<Tier, number>();
    const out = list.map((a) => {
      const n = per.get(a.tier) ?? 0;
      per.set(a.tier, n + 1);
      return { ...a, sortOrder: n };
    });
    this.value.set(out);
  }
}
