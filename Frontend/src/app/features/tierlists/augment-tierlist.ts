import { Component, computed, inject, signal } from '@angular/core';
import { GameDataStore } from '../../core/game-data-store';
import { AuthService } from '../../core/auth.service';
import { GameEntity } from '../../core/models';
import { canEdit } from '../comps/comps.models';
import { CompTiertray, TierAssign } from '../comps/comp-tiertray';
import { TierlistsNav } from './tierlists-nav';
import { TierlistsService } from './tierlists.service';
import { AUGMENT_RARITIES } from './tierlists.models';

/** Augments tierlist (ADR 0009): one S/A/B/C/X list + a multi-select rarity filter (Silver/Gold/
 *  Prismatic) that hides icons without declassing them. Drag-and-drop reused from the comps tiertray. */
@Component({
  selector: 'app-augment-tierlist',
  imports: [TierlistsNav, CompTiertray],
  templateUrl: './augment-tierlist.html',
  styleUrl: './tierlists.scss',
})
export class AugmentTierlist {
  private readonly gameData = inject(GameDataStore);
  private readonly auth = inject(AuthService);
  private readonly svc = inject(TierlistsService);

  protected readonly rarities = AUGMENT_RARITIES;
  /** This ladder shows D (not X) for the worst tier. Storage stays the ENUM 'X'. */
  protected readonly tierLabels = { X: 'D' } as const;
  protected readonly assign = signal<TierAssign[]>([]);
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly canEdit = computed(() => canEdit(this.auth.user()?.role));

  /** Selected rarities (multi-select). All active by default = everything shown. */
  protected readonly selected = signal<Set<number>>(new Set(AUGMENT_RARITIES.map((r) => r.value)));

  /** Display filter fed to the tiertray: hide augments whose rarity is unchecked (never declasses). */
  protected readonly visible = computed<(e: GameEntity) => boolean>(() => {
    const sel = this.selected();
    return (e) => sel.has(e.tier ?? 0);
  });

  constructor() {
    void this.reload();
  }

  private async reload(): Promise<void> {
    this.loading.set(true);
    try {
      await this.gameData.ready();
      const rows = await this.svc.listAugmentTiers(this.gameData.gameVersionId());
      this.assign.set(rows.map((r) => ({ ddragonId: r.ddragonId, tier: r.tier, sortOrder: r.sortOrder })));
    } catch {
      this.error.set('Impossible de charger la tierlist des augments.');
    } finally {
      this.loading.set(false);
    }
  }

  protected toggleRarity(value: number): void {
    const next = new Set(this.selected());
    if (next.has(value)) next.delete(value);
    else next.add(value);
    // Never empty: re-toggling the last active rarity shows everything again.
    if (next.size === 0) for (const r of AUGMENT_RARITIES) next.add(r.value);
    this.selected.set(next);
  }

  protected async onChange(next: TierAssign[]): Promise<void> {
    this.assign.set(next);
    await this.persist();
  }

  private async persist(): Promise<void> {
    const byId = this.gameData.augmentsById();
    try {
      await this.svc.saveAugmentTiers({
        gameVersionId: this.gameData.gameVersionId(),
        augments: this.assign()
          .map((a) => ({ augmentId: byId.get(a.ddragonId)?.id ?? 0, tier: a.tier, sortOrder: a.sortOrder, note: null }))
          .filter((a) => a.augmentId > 0),
      });
    } catch {
      this.error.set("Échec de l'enregistrement.");
      await this.reload();
    }
  }
}
