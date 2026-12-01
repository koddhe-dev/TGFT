import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { GameDataStore } from '../../core/game-data-store';
import { imageUrl } from '../../core/image-url';
import { BoardStore } from '../board/board-store';
import { Board, BoardHover } from '../board/board';
import { Pool } from '../board/pool';
import { HoverTip } from '../board/hover-tip';
import { CompsService } from './comps.service';
import { CompTiertray, TierAssign } from './comp-tiertray';
import { CompWrite, PLAYSTYLE_TAGS, TIERS, Tier } from './comps.models';

/** Create/edit a comp guide, composing the board with the shared builder components. */
@Component({
  selector: 'app-comp-editor',
  imports: [Board, Pool, HoverTip, CompTiertray, RouterLink],
  templateUrl: './comp-editor.html',
  styleUrl: './comp-editor.scss',
})
export class CompEditor {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly gameData = inject(GameDataStore);
  private readonly comps = inject(CompsService);

  protected readonly board = new BoardStore(this.gameData);
  protected readonly tiers = TIERS;
  protected readonly suggestedTags = PLAYSTYLE_TAGS;
  protected readonly hover = signal<BoardHover | null>(null);

  protected readonly editId = signal<number | null>(null);
  protected readonly name = signal('');
  protected readonly tier = signal<Tier>('X');
  protected readonly iconDdragonId = signal<string>('');
  protected readonly rationale = signal('');
  protected readonly notes = signal('');
  protected readonly tips = signal('');
  protected readonly tags = signal<string[]>([]);
  protected readonly tagInput = signal('');
  protected readonly itemTiers = signal<TierAssign[]>([]);
  protected readonly augmentTiers = signal<TierAssign[]>([]);
  protected readonly carrySet = signal<Set<string>>(new Set());
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);

  /** Units currently on the board (for the carry checkboxes + icon selector). */
  protected readonly placedUnits = computed(() =>
    this.board.board().placements.map((p) => ({ ddragonId: p.ddragonId, unit: this.gameData.unit(p.ddragonId) })),
  );

  constructor() {
    this.gameData.load();
    const idParam = this.route.snapshot.paramMap.get('id');
    if (idParam) void this.loadForEdit(Number(idParam));
  }

  private async loadForEdit(id: number): Promise<void> {
    this.editId.set(id);
    try {
      const c = await this.comps.getComp(id);
      await this.gameData.ready();
      this.name.set(c.name);
      this.tier.set(c.tier);
      this.iconDdragonId.set(c.iconDdragonId ?? '');
      this.rationale.set(c.rationale ?? '');
      this.notes.set(c.notes ?? '');
      this.tips.set(c.tips ?? '');
      this.tags.set([...c.tags]);
      this.itemTiers.set(c.itemTiers.map((it) => ({ ddragonId: it.ddragonId, tier: it.tier, sortOrder: it.sortOrder })));
      this.augmentTiers.set(c.augments.map((a) => ({ ddragonId: a.ddragonId, tier: a.tier, sortOrder: a.sortOrder })));
      this.carrySet.set(new Set(c.units.filter((u) => u.isCarry).map((u) => u.ddragonId)));
      this.board.setBoard({
        setNumber: this.gameData.setNumberFromLabel(),
        placements: c.units
          .filter((u) => u.boardPos)
          .map((u) => ({ ddragonId: u.ddragonId, pos: u.boardPos!, star: u.starLevel, items: u.items.map((i) => i.ddragonId) })),
        augments: [],
      });
    } catch {
      this.error.set('Guide introuvable.');
    }
  }

  protected readonly img = imageUrl;

  protected onName(e: Event): void { this.name.set((e.target as HTMLInputElement).value); }
  protected onTier(e: Event): void { this.tier.set((e.target as HTMLSelectElement).value as Tier); }
  protected onIcon(e: Event): void { this.iconDdragonId.set((e.target as HTMLSelectElement).value); }
  protected onRationale(e: Event): void { this.rationale.set((e.target as HTMLTextAreaElement).value); }
  protected onNotes(e: Event): void { this.notes.set((e.target as HTMLTextAreaElement).value); }
  protected onTips(e: Event): void { this.tips.set((e.target as HTMLTextAreaElement).value); }

  // --- tags ------------------------------------------------------------------

  protected onTagInput(e: Event): void { this.tagInput.set((e.target as HTMLInputElement).value); }

  protected addTag(raw: string): void {
    const tag = raw.trim().toLowerCase();
    if (!tag) return;
    if (!this.tags().some((t) => t.toLowerCase() === tag)) this.tags.update((list) => [...list, tag]);
    this.tagInput.set('');
  }

  protected onTagKey(e: KeyboardEvent): void {
    if (e.key === 'Enter' || e.key === ',') {
      e.preventDefault();
      this.addTag(this.tagInput());
    }
  }

  protected removeTag(tag: string): void {
    this.tags.update((list) => list.filter((t) => t !== tag));
  }

  protected toggleTag(tag: string): void {
    this.tags().some((t) => t.toLowerCase() === tag.toLowerCase()) ? this.removeTag(tag) : this.addTag(tag);
  }

  protected hasTag(tag: string): boolean {
    return this.tags().some((t) => t.toLowerCase() === tag.toLowerCase());
  }

  protected toggleCarry(ddragonId: string): void {
    this.carrySet.update((s) => {
      const next = new Set(s);
      next.has(ddragonId) ? next.delete(ddragonId) : next.add(ddragonId);
      return next;
    });
  }

  protected async save(): Promise<void> {
    this.error.set(null);
    const gvId = this.gameData.gameVersionId();
    if (!this.name().trim()) { this.error.set('Le nom est requis.'); return; }
    if (this.board.board().placements.length === 0) { this.error.set('Place au moins une unité.'); return; }

    const iconUnitId = this.iconDdragonId() ? this.gameData.unit(this.iconDdragonId())?.id ?? null : null;
    const dto: CompWrite = {
      gameVersionId: gvId,
      name: this.name().trim(),
      tier: this.tier(),
      iconUnitId,
      rationale: this.rationale().trim() || null,
      notes: this.notes().trim() || null,
      tips: this.tips().trim() || null,
      tags: this.tags(),
      units: this.board.board().placements.map((p) => {
        const unit = this.gameData.unit(p.ddragonId);
        return {
          unitId: unit?.id ?? 0,
          starLevel: p.star,
          isCarry: this.carrySet().has(p.ddragonId),
          boardPos: p.pos,
          items: p.items
            .map((id, i) => ({ itemId: this.gameData.item(id)?.id ?? 0, priority: i }))
            .filter((x) => x.itemId !== 0),
        };
      }).filter((u) => u.unitId !== 0),
      itemTiers: this.itemTiers()
        .map((a) => ({ itemId: this.gameData.item(a.ddragonId)?.id ?? 0, tier: a.tier, sortOrder: a.sortOrder }))
        .filter((x) => x.itemId !== 0),
      augments: this.augmentTiers()
        .map((a) => ({ augmentId: this.gameData.augment(a.ddragonId)?.id ?? 0, tier: a.tier, sortOrder: a.sortOrder }))
        .filter((x) => x.augmentId !== 0),
    };

    this.saving.set(true);
    try {
      const id = this.editId();
      if (id) {
        await this.comps.updateComp(id, dto);
        await this.router.navigate(['/comps', id]);
      } else {
        const created = await this.comps.createComp(dto);
        await this.router.navigate(['/comps', created.id]);
      }
    } catch {
      this.error.set('Échec de l\'enregistrement.');
    } finally {
      this.saving.set(false);
    }
  }
}
