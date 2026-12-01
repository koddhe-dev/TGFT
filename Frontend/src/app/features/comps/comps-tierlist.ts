import { Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { GameDataStore } from '../../core/game-data-store';
import { AuthService } from '../../core/auth.service';
import { imageUrl } from '../../core/image-url';
import { CompsService } from './comps.service';
import { CompsNav } from './comps-nav';
import { CompListItem, CompOrder, TIERS, Tier, canEdit } from './comps.models';

/** Tierlist view: comps by tier, click → full guide. Contributors get an edit mode with drag-drop. */
@Component({
  selector: 'app-comps-tierlist',
  imports: [CompsNav],
  templateUrl: './comps-tierlist.html',
  styleUrl: './comps-tierlist.scss',
})
export class CompsTierlist {
  private readonly gameData = inject(GameDataStore);
  private readonly auth = inject(AuthService);
  private readonly comps = inject(CompsService);
  private readonly router = inject(Router);

  protected readonly tiers = TIERS;
  protected readonly items = signal<CompListItem[]>([]);
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly editMode = signal(false);
  protected readonly dragId = signal<number | null>(null);

  protected readonly canEdit = computed(() => canEdit(this.auth.user()?.role));
  protected readonly img = imageUrl;

  /** Comps grouped by tier, sorted within each tier — memoized so the template doesn't refilter. */
  protected readonly byTier = computed<Record<Tier, CompListItem[]>>(() => {
    const grouped = { S: [], A: [], B: [], C: [], X: [] } as Record<Tier, CompListItem[]>;
    for (const c of this.items()) grouped[c.tier]?.push(c);
    for (const t of TIERS) grouped[t].sort((a, b) => a.sortOrder - b.sortOrder);
    return grouped;
  });

  constructor() {
    void this.reload();
  }

  private async reload(): Promise<void> {
    this.loading.set(true);
    try {
      await this.gameData.ready();
      this.items.set(await this.comps.listComps(this.gameData.gameVersionId()));
    } catch {
      this.error.set('Impossible de charger les compos.');
    } finally {
      this.loading.set(false);
    }
  }

  protected open(c: CompListItem): void {
    if (!this.editMode()) void this.router.navigate(['/comps', c.id]);
  }

  protected create(): void {
    void this.router.navigate(['/comps/new']);
  }

  protected edit(c: CompListItem, ev: Event): void {
    ev.stopPropagation();
    void this.router.navigate(['/comps', c.id, 'edit']);
  }

  protected async remove(c: CompListItem, ev: Event): Promise<void> {
    ev.stopPropagation();
    if (!confirm(`Supprimer la compo « ${c.name} » ?`)) return;
    await this.comps.deleteComp(c.id);
    this.items.update((list) => list.filter((x) => x.id !== c.id));
  }

  // --- drag & drop reorder ---------------------------------------------------

  protected onDragStart(c: CompListItem): void {
    if (this.editMode()) this.dragId.set(c.id);
  }

  /** Drop onto a card = insert before it; drop onto a tier row = append to that tier. */
  protected async onDrop(targetTier: Tier, before: CompListItem | null): Promise<void> {
    const id = this.dragId();
    this.dragId.set(null);
    if (id === null) return;

    const list = [...this.items()];
    const moving = list.find((c) => c.id === id);
    if (!moving) return;

    const rest = list.filter((c) => c.id !== id);
    moving.tier = targetTier;

    // Rebuild the target tier order with `moving` inserted at the right spot.
    const target = rest.filter((c) => c.tier === targetTier);
    const others = rest.filter((c) => c.tier !== targetTier);
    const idx = before ? target.findIndex((c) => c.id === before.id) : target.length;
    target.splice(idx < 0 ? target.length : idx, 0, moving);
    target.forEach((c, i) => (c.sortOrder = i));

    this.items.set([...others, ...target]);
    const orders: CompOrder[] = target.map((c) => ({ id: c.id, tier: c.tier, sortOrder: c.sortOrder }));
    try {
      await this.comps.reorder(orders);
    } catch {
      this.error.set('Échec de la réorganisation.');
      await this.reload();
    }
  }
}
