import { Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { GameDataStore } from '../../core/game-data-store';
import { AuthService } from '../../core/auth.service';
import { imageUrl } from '../../core/image-url';
import { isBuildableItem } from '../../core/items';
import { GameEntity } from '../../core/models';
import { CompsService } from './comps.service';
import { CompsNav } from './comps-nav';
import { CompListItem, ConditionGroup, TIERS, Tier, canEdit } from './comps.models';

/** Conditions view: "this item makes this comp <tier>" as an auto-generated flowchart. */
@Component({
  selector: 'app-conditions-view',
  imports: [CompsNav],
  templateUrl: './conditions-view.html',
  styleUrl: './conditions-view.scss',
})
export class ConditionsView {
  private readonly gameData = inject(GameDataStore);
  private readonly auth = inject(AuthService);
  private readonly comps = inject(CompsService);
  private readonly router = inject(Router);

  protected readonly tiers = TIERS;
  protected readonly groups = signal<ConditionGroup[]>([]);
  protected readonly compList = signal<CompListItem[]>([]);
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly showForm = signal(false);
  protected readonly canEdit = computed(() => canEdit(this.auth.user()?.role));

  // form fields (item & comp are chosen by typeahead search, not selects)
  protected readonly fItem = signal(''); // selected item id, or '' while searching
  protected readonly fComp = signal(''); // selected comp id, or '' while searching
  protected readonly fTier = signal<Tier>('A');
  protected readonly fNote = signal('');
  protected readonly itemQuery = signal('');
  protected readonly compQuery = signal('');

  /** Only buildable items can trigger a condition (complets/radiants/artefacts/emblèmes). */
  protected readonly items = computed(() => (this.gameData.data()?.items ?? []).filter(isBuildableItem));
  protected readonly itemMatches = computed<GameEntity[]>(() => {
    const q = this.itemQuery().toLowerCase().trim();
    if (!q) return [];
    return this.items().filter((i) => i.name.toLowerCase().includes(q)).slice(0, 8);
  });
  protected readonly compMatches = computed<CompListItem[]>(() => {
    const q = this.compQuery().toLowerCase().trim();
    if (!q) return [];
    return this.compList().filter((c) => c.name.toLowerCase().includes(q)).slice(0, 8);
  });
  protected readonly img = imageUrl;

  constructor() {
    void this.reload();
  }

  private async reload(): Promise<void> {
    this.loading.set(true);
    try {
      await this.gameData.ready();
      const gvId = this.gameData.gameVersionId();
      const [groups, list] = await Promise.all([
        this.comps.listConditions(gvId),
        this.comps.listComps(gvId),
      ]);
      this.groups.set(groups);
      this.compList.set(list);
    } catch {
      this.error.set('Impossible de charger les conditions.');
    } finally {
      this.loading.set(false);
    }
  }

  protected open(compId: number): void {
    void this.router.navigate(['/comps', compId]);
  }

  protected async add(): Promise<void> {
    if (!this.fItem() || !this.fComp()) { this.error.set('Item et compo requis.'); return; }
    try {
      await this.comps.createCondition({
        gameVersionId: this.gameData.gameVersionId(),
        triggerItemId: Number(this.fItem()),
        compId: Number(this.fComp()),
        contextualTier: this.fTier(),
        note: this.fNote().trim() || null,
        sortOrder: 0,
      });
      this.fNote.set('');
      this.showForm.set(false);
      await this.reload();
    } catch {
      this.error.set('Ajout impossible.');
    }
  }

  protected async remove(id: number): Promise<void> {
    if (!confirm('Supprimer cette condition ?')) return;
    await this.comps.deleteCondition(id);
    await this.reload();
  }

  // typeahead: typing clears the current selection so the suggestion list reopens.
  protected onItemQuery(e: Event) { this.itemQuery.set((e.target as HTMLInputElement).value); this.fItem.set(''); }
  protected onCompQuery(e: Event) { this.compQuery.set((e.target as HTMLInputElement).value); this.fComp.set(''); }
  protected pickItem(i: GameEntity) { this.fItem.set(String(i.id)); this.itemQuery.set(i.name); }
  protected pickComp(c: CompListItem) { this.fComp.set(String(c.id)); this.compQuery.set(c.name); }
  protected setTier(e: Event) { this.fTier.set((e.target as HTMLSelectElement).value as Tier); }
  protected setNote(e: Event) { this.fNote.set((e.target as HTMLInputElement).value); }
}
