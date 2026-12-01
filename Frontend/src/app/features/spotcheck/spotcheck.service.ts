import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import {
  SpotcheckAttemptWrite,
  SpotcheckDetail,
  SpotcheckJustifications,
  SpotcheckListItem,
  SpotcheckWrite,
} from './spotcheck.models';

/** REST client for the augment Spotcheck (ADR 0011). Writes require Admin/Contributeur (API-enforced). */
@Injectable({ providedIn: 'root' })
export class SpotcheckService {
  private readonly http = inject(HttpClient);
  private readonly opts = { withCredentials: true };

  list(gameVersionId: number): Promise<SpotcheckListItem[]> {
    return firstValueFrom(
      this.http.get<SpotcheckListItem[]>(`/api/spotchecks?gameVersionId=${gameVersionId}`, this.opts),
    );
  }

  get(id: number): Promise<SpotcheckDetail> {
    return firstValueFrom(this.http.get<SpotcheckDetail>(`/api/spotchecks/${id}`, this.opts));
  }

  /** Upload one spot image, returning its stored path (fed into create). */
  uploadImage(file: File): Promise<{ path: string }> {
    const form = new FormData();
    form.append('file', file);
    return firstValueFrom(this.http.post<{ path: string }>('/api/spotchecks/images', form, this.opts));
  }

  create(dto: SpotcheckWrite): Promise<{ id: number }> {
    return firstValueFrom(this.http.post<{ id: number }>('/api/spotchecks', dto, this.opts));
  }

  delete(id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(`/api/spotchecks/${id}`, this.opts));
  }

  submit(id: number, dto: SpotcheckAttemptWrite): Promise<void> {
    return firstValueFrom(this.http.post<void>(`/api/spotchecks/${id}/attempts`, dto, this.opts));
  }

  justifications(id: number): Promise<SpotcheckJustifications> {
    return firstValueFrom(
      this.http.get<SpotcheckJustifications>(`/api/spotchecks/${id}/justifications`, this.opts),
    );
  }
}
