import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { GameDataStore } from '../../core/game-data-store';
import { AuthService } from '../../core/auth.service';
import { imageUrl } from '../../core/image-url';
import { BoardStore } from '../board/board-store';
import { Board, BoardHover } from '../board/board';
import { HoverTip } from '../board/hover-tip';
import { CompsService } from './comps.service';
import { CompDetail, TIERS, Tier, canEdit } from './comps.models';

/** Full comp guide: board (read-only), items per carry, augments, rationale, notes. */
@Component({
  selector: 'app-comp-guide',
  imports: [Board, HoverTip, RouterLink],
  templateUrl: './comp-guide.html',
  styleUrl: './comp-guide.scss',
})
export class CompGuide {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly gameData = inject(GameDataStore);
  private readonly auth = inject(AuthService);
  private readonly comps = inject(CompsService);

  protected readonly board = new BoardStore(this.gameData);
  protected readonly comp = signal<CompDetail | null>(null);
  protected readonly hover = signal<BoardHover | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly canEdit = computed(() => canEdit(this.auth.user()?.role));
  protected readonly tiers = TIERS;

  /** Carries first, then supports; only units that have items are worth listing in detail. */
  protected readonly carries = computed(() =>
    (this.comp()?.units ?? [])
      .filter((u) => u.isCarry || u.items.length > 0)
      .sort((a, b) => Number(b.isCarry) - Number(a.isCarry)),
  );

  /** Item tierlist grouped into non-empty tiers, in S→X order. */
  protected readonly itemTiers = computed(() => groupByTier(this.comp()?.itemTiers ?? []));
  /** Augment tierlist grouped into non-empty tiers, in S→X order. */
  protected readonly augmentTiers = computed(() => groupByTier(this.comp()?.augments ?? []));

  constructor() {
    this.gameData.load();
    const id = Number(this.route.snapshot.paramMap.get('id'));
    void this.load(id);
  }

  private async load(id: number): Promise<void> {
    try {
      const comp = await this.comps.getComp(id);
      this.comp.set(comp);
      await this.gameData.ready();
      const setNumber = this.gameData.setNumberFromLabel();
      this.board.setBoard({
        setNumber,
        placements: comp.units
          .filter((u) => u.boardPos)
          .map((u) => ({ ddragonId: u.ddragonId, pos: u.boardPos!, star: u.starLevel, items: u.items.map((i) => i.ddragonId) })),
        augments: [],
      });
    } catch {
      this.error.set('Guide introuvable.');
    }
  }

  protected readonly img = imageUrl;

  protected editComp(): void {
    const c = this.comp();
    if (c) void this.router.navigate(['/comps', c.id, 'edit']);
  }
}

/** Group tiered items/augments into non-empty S→X buckets, ordered within each tier. */
function groupByTier<T extends { tier: Tier; sortOrder: number }>(list: T[]): { tier: Tier; entries: T[] }[] {
  const grouped = { S: [], A: [], B: [], C: [], X: [] } as Record<Tier, T[]>;
  for (const e of list) grouped[e.tier]?.push(e);
  return TIERS.map((tier) => ({ tier, entries: grouped[tier].sort((a, b) => a.sortOrder - b.sortOrder) })).filter(
    (g) => g.entries.length,
  );
}
