import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { GameDataStore } from '../../core/game-data-store';
import { imageUrl } from '../../core/image-url';
import { BoardStore } from '../board/board-store';
import { Board, BoardHover } from '../board/board';
import { Pool } from '../board/pool';
import { HoverTip } from '../board/hover-tip';
import { CompsService } from './comps.service';
import { CompListItem, EarlyBoardWrite, TIERS, Tier } from './comps.models';

/** Create an early opening board (reuses the shared board components). */
@Component({
  selector: 'app-early-editor',
  imports: [Board, Pool, HoverTip, RouterLink],
  templateUrl: './early-editor.html',
  styleUrl: './early-editor.scss',
})
export class EarlyEditor {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly gameData = inject(GameDataStore);
  private readonly comps = inject(CompsService);

  protected readonly board = new BoardStore(this.gameData);
  protected readonly tiers = TIERS;
  protected readonly hover = signal<BoardHover | null>(null);

  protected readonly editId = signal<number | null>(null);
  protected readonly name = signal('');
  protected readonly tier = signal<Tier>('A');
  protected readonly note = signal('');
  protected readonly targetIds = signal<number[]>([]);
  protected readonly compList = signal<CompListItem[]>([]);
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly targets = computed(() =>
    this.targetIds().map((id) => this.compList().find((c) => c.id === id)).filter((c): c is CompListItem => !!c),
  );

  constructor() {
    this.gameData.load();
    const idParam = this.route.snapshot.paramMap.get('id');
    void this.init(idParam ? Number(idParam) : null);
  }

  private async init(id: number | null): Promise<void> {
    await this.gameData.ready();
    this.compList.set(await this.comps.listComps(this.gameData.gameVersionId()));
    if (id === null) return;
    this.editId.set(id);
    try {
      const b = await this.comps.getEarlyBoard(id);
      this.name.set(b.name);
      this.tier.set(b.tier);
      this.note.set(b.note ?? '');
      this.targetIds.set(b.comps.map((c) => c.compId));
      this.board.setBoard({
        setNumber: this.gameData.setNumberFromLabel(),
        placements: b.units
          .filter((u) => u.boardPos)
          .map((u) => ({ ddragonId: u.ddragonId, pos: u.boardPos!, star: u.starLevel, items: [] })),
        augments: [],
      });
    } catch {
      this.error.set('Board introuvable.');
    }
  }

  protected readonly img = imageUrl;

  protected onName(e: Event) { this.name.set((e.target as HTMLInputElement).value); }
  protected onTier(e: Event) { this.tier.set((e.target as HTMLSelectElement).value as Tier); }
  protected onNote(e: Event) { this.note.set((e.target as HTMLInputElement).value); }

  protected addTarget(e: Event): void {
    const id = Number((e.target as HTMLSelectElement).value);
    (e.target as HTMLSelectElement).value = '';
    if (id && !this.targetIds().includes(id)) this.targetIds.update((ids) => [...ids, id]);
  }
  protected removeTarget(id: number): void {
    this.targetIds.update((ids) => ids.filter((x) => x !== id));
  }

  protected async save(): Promise<void> {
    this.error.set(null);
    if (!this.name().trim()) { this.error.set('Le nom est requis.'); return; }
    const dto: EarlyBoardWrite = {
      gameVersionId: this.gameData.gameVersionId(),
      name: this.name().trim(),
      tier: this.tier(),
      note: this.note().trim() || null,
      units: this.board.board().placements.map((p) => ({
        unitId: this.gameData.unit(p.ddragonId)?.id ?? 0,
        starLevel: p.star,
        boardPos: p.pos,
      })).filter((u) => u.unitId !== 0),
      comps: this.targetIds().map((id, i) => ({ compId: id, importanceOrder: i })),
    };
    this.saving.set(true);
    try {
      const id = this.editId();
      if (id) await this.comps.updateEarlyBoard(id, dto);
      else await this.comps.createEarlyBoard(dto);
      await this.router.navigate(['/comps/early']);
    } catch {
      this.error.set('Échec de l\'enregistrement.');
    } finally {
      this.saving.set(false);
    }
  }
}
