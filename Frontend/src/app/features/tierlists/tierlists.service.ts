import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import {
  AugmentTier,
  AugmentTiersWrite,
  ItemTier,
  ItemTierCategory,
  ItemTiersWrite,
} from './tierlists.models';

/** REST client for the top-level Tier List tab (ADR 0009). Writes require Admin/Contributeur (API-enforced). */
@Injectable({ providedIn: 'root' })
export class TierlistsService {
  private readonly http = inject(HttpClient);
  private readonly opts = { withCredentials: true };

  // Augments
  listAugmentTiers(gameVersionId: number): Promise<AugmentTier[]> {
    return firstValueFrom(
      this.http.get<AugmentTier[]>(`/api/augment-tiers?gameVersionId=${gameVersionId}`, this.opts),
    );
  }
  saveAugmentTiers(dto: AugmentTiersWrite): Promise<void> {
    return firstValueFrom(this.http.put<void>('/api/augment-tiers', dto, this.opts));
  }

  // Items
  listItemTiers(gameVersionId: number, category: ItemTierCategory): Promise<ItemTier[]> {
    return firstValueFrom(
      this.http.get<ItemTier[]>(`/api/item-tiers?gameVersionId=${gameVersionId}&category=${category}`, this.opts),
    );
  }
  saveItemTiers(dto: ItemTiersWrite): Promise<void> {
    return firstValueFrom(this.http.put<void>('/api/item-tiers', dto, this.opts));
  }
}
