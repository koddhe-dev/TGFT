import { Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { GameDataStore } from '../../core/game-data-store';
import { AuthService } from '../../core/auth.service';
import { imageUrl } from '../../core/image-url';
import { BoardStore } from '../board/board-store';
import { Board, BoardHover } from '../board/board';
import { HoverTip } from '../board/hover-tip';
import { CompsService } from './comps.service';
import { CompsNav } from './comps-nav';
import { EarlyBoard, Holding, TIERS, Tier, canEdit } from './comps.models';

interface BoardView {
  data: EarlyBoard;
  store: BoardStore;
}

/** Early game view: opening boards + their target comps, boards tierlist, and holdings tierlist. */
@Component({
  selector: 'app-early-view',
  imports: [Board, HoverTip, CompsNav],
  templateUrl: './early-view.html',
  styleUrl: './early-view.scss',
})
export class EarlyView {
  private readonly gameData = inject(GameDataStore);
  private readonly auth = inject(AuthService);
  private readonly comps = inject(CompsService);
  private readonly router = inject(Router);

  protected readonly tiers = TIERS;
  protected readonly boards = signal<BoardView[]>([]);
  protected readonly holdings = signal<Holding[]>([]);
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly hover = signal<BoardHover | null>(null);
  protected readonly canEdit = computed(() => canEdit(this.auth.user()?.role));

  // holdings inline editor (drag a champion into a tier row)
  protected readonly hSearch = signal('');
  protected readonly dragUnit = signal<number | null>(null);
  protected readonly units = computed(() => this.gameData.data()?.units ?? []);
  protected readonly heldIds = computed(() => new Set(this.holdings().map((h) => h.unitId)));
  /** Picker: only low-cost units (≤3 — you don't hold 4/5-costs early), search-filtered, sorted by cost. */
  protected readonly pickUnits = computed(() => {
    const q = this.hSearch().trim().toLowerCase();
    const list = this.units()
      .filter((u) => (u.cost ?? 99) <= 3)
      .sort((a, b) => (a.cost ?? 0) - (b.cost ?? 0) || a.name.localeCompare(b.name));
    return q ? list.filter((u) => u.name.toLowerCase().includes(q)) : list;
  });
  protected readonly img = imageUrl;

  /** Grouped once per data change instead of refiltering on every render (incl. hover ticks). */
  protected readonly boardsByTier = computed<Record<Tier, BoardView[]>>(() => {
    const grouped = { S: [], A: [], B: [], C: [], X: [] } as Record<Tier, BoardView[]>;
    for (const b of this.boards()) grouped[b.data.tier]?.push(b);
    return grouped;
  });
  protected readonly holdingsByTier = computed<Record<Tier, Holding[]>>(() => {
    const grouped = { S: [], A: [], B: [], C: [], X: [] } as Record<Tier, Holding[]>;
    for (const h of this.holdings()) grouped[h.tier]?.push(h);
    return grouped;
  });

  constructor() {
    void this.reload();
  }

  private async reload(): Promise<void> {
    this.loading.set(true);
    try {
      await this.gameData.ready();
      const gvId = this.gameData.gameVersionId();
      const setNumber = this.gameData.setNumberFromLabel();
      const [boards, holdings] = await Promise.all([
        this.comps.listEarlyBoards(gvId),
        this.comps.listHoldings(gvId),
      ]);
      this.boards.set(boards.map((b) => {
        const store = new BoardStore(this.gameData);
        store.setBoard({
          setNumber,
          placements: b.units.filter((u) => u.boardPos).map((u) => ({ ddragonId: u.ddragonId, pos: u.boardPos!, star: u.starLevel, items: [] })),
          augments: [],
        });
        return { data: b, store };
      }));
      this.holdings.set(holdings);
    } catch {
      this.error.set('Impossible de charger l\'early game.');
    } finally {
      this.loading.set(false);
    }
  }

  protected openComp(compId: number): void {
    void this.router.navigate(['/comps', compId]);
  }

  protected createBoard(): void {
    void this.router.navigate(['/comps/early/new']);
  }

  protected editBoard(id: number, ev: Event): void {
    ev.stopPropagation();
    void this.router.navigate(['/comps/early', id, 'edit']);
  }

  protected async deleteBoard(id: number, ev: Event): Promise<void> {
    ev.stopPropagation();
    if (!confirm('Supprimer ce board early ?')) return;
    await this.comps.deleteEarlyBoard(id);
    await this.reload();
  }

  // --- holdings editing (drag & drop) ----------------------------------------

  protected setHSearch(e: Event) { this.hSearch.set((e.target as HTMLInputElement).value); }
  protected onUnitDragStart(unitId: number | undefined) { this.dragUnit.set(unitId ?? null); }
  protected onUnitDragEnd() { this.dragUnit.set(null); }

  /** Drop a dragged champion (from the picker or another tier row) into `tier`. */
  protected async dropOnTier(tier: Tier): Promise<void> {
    const unitId = this.dragUnit();
    this.dragUnit.set(null);
    if (unitId) await this.place(unitId, tier);
  }

  /** Add the champion to `tier` — or move it there if already held. */
  private async place(unitId: number, tier: Tier): Promise<void> {
    const unit = this.units().find((u) => u.id === unitId);
    if (!unit) return;
    const existing = this.holdings().filter((h) => h.unitId !== unitId);
    const next: Holding = {
      unitId, ddragonId: unit.ddragonId, name: unit.name, imagePath: unit.imagePath ?? null,
      cost: unit.cost ?? null, tier, sortOrder: 0, note: null,
    };
    this.holdings.set([...existing, next]);
    await this.persistHoldings();
  }

  protected async removeHolding(unitId: number): Promise<void> {
    this.holdings.set(this.holdings().filter((h) => h.unitId !== unitId));
    await this.persistHoldings();
  }

  private async persistHoldings(): Promise<void> {
    try {
      await this.comps.saveHoldings({
        gameVersionId: this.gameData.gameVersionId(),
        holdings: this.holdings().map((h, i) => ({ unitId: h.unitId, tier: h.tier, sortOrder: i, note: h.note })),
      });
    } catch {
      this.error.set('Échec de l\'enregistrement des holdings.');
      await this.reload();
    }
  }
}
