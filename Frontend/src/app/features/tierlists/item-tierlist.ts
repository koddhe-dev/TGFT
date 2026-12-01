import { Component, computed, inject, signal } from '@angular/core';
import { GameDataStore } from '../../core/game-data-store';
import { AuthService } from '../../core/auth.service';
import { GameEntity } from '../../core/models';
import { canEdit } from '../comps/comps.models';
import { CompTiertray, TierAssign } from '../comps/comp-tiertray';
import { TierlistsNav } from './tierlists-nav';
import { TierlistsService } from './tierlists.service';
import { ITEM_TIER_TABS, ItemTierCategory } from './tierlists.models';

/** Items tierlists (ADR 0009): three independent S/A/B/C/X lists — Craftable / Emblème / Forgé —
 *  each scoped to one Data Dragon item category. Drag-and-drop reused from the comps tiertray. */
@Component({
  selector: 'app-item-tierlist',
  imports: [TierlistsNav, CompTiertray],
  templateUrl: './item-tierlist.html',
  styleUrl: './tierlists.scss',
})
export class ItemTierlist {
  private readonly gameData = inject(GameDataStore);
  private readonly auth = inject(AuthService);
  private readonly svc = inject(TierlistsService);

  protected readonly tabs = ITEM_TIER_TABS;
  /** This ladder shows D (not X) for the worst tier. Storage stays the ENUM 'X'. */
  protected readonly tierLabels = { X: 'D' } as const;
  protected readonly category = signal<ItemTierCategory>('craftable');
  protected readonly assign = signal<TierAssign[]>([]);
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly canEdit = computed(() => canEdit(this.auth.user()?.role));

  /** Display filter fed to the tiertray: only items of the active category (excludes components/support). */
  protected readonly visible = computed<(e: GameEntity) => boolean>(() => {
    const cat = this.category();
    return (e) => e.category === cat;
  });

  constructor() {
    void this.reload();
  }

  protected async selectTab(cat: ItemTierCategory): Promise<void> {
    if (cat === this.category()) return;
    this.category.set(cat);
    await this.reload();
  }

  private async reload(): Promise<void> {
    this.loading.set(true);
    try {
      await this.gameData.ready();
      const rows = await this.svc.listItemTiers(this.gameData.gameVersionId(), this.category());
      this.assign.set(rows.map((r) => ({ ddragonId: r.ddragonId, tier: r.tier, sortOrder: r.sortOrder })));
    } catch {
      this.error.set('Impossible de charger la tierlist des items.');
    } finally {
      this.loading.set(false);
    }
  }

  protected async onChange(next: TierAssign[]): Promise<void> {
    this.assign.set(next);
    await this.persist();
  }

  private async persist(): Promise<void> {
    const byId = this.gameData.itemsById();
    try {
      await this.svc.saveItemTiers({
        gameVersionId: this.gameData.gameVersionId(),
        category: this.category(),
        items: this.assign()
          .map((a) => ({ itemId: byId.get(a.ddragonId)?.id ?? 0, tier: a.tier, sortOrder: a.sortOrder, note: null }))
          .filter((i) => i.itemId > 0),
      });
    } catch {
      this.error.set("Échec de l'enregistrement.");
      await this.reload();
    }
  }
}
