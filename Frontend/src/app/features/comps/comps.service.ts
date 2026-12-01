import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import {
  CompDetail,
  CompListItem,
  CompOrder,
  CompWrite,
  ConditionGroup,
  ConditionWrite,
  EarlyBoard,
  EarlyBoardWrite,
  Holding,
  HoldingsWrite,
} from './comps.models';

/** REST client for the comps hub (ADR 0007). Writes require Admin/Contributeur (enforced API-side). */
@Injectable({ providedIn: 'root' })
export class CompsService {
  private readonly http = inject(HttpClient);
  private readonly opts = { withCredentials: true };

  // Comps
  listComps(gameVersionId: number): Promise<CompListItem[]> {
    return firstValueFrom(this.http.get<CompListItem[]>(`/api/comps?gameVersionId=${gameVersionId}`, this.opts));
  }
  getComp(id: number): Promise<CompDetail> {
    return firstValueFrom(this.http.get<CompDetail>(`/api/comps/${id}`, this.opts));
  }
  createComp(dto: CompWrite): Promise<{ id: number }> {
    return firstValueFrom(this.http.post<{ id: number }>('/api/comps', dto, this.opts));
  }
  updateComp(id: number, dto: CompWrite): Promise<void> {
    return firstValueFrom(this.http.put<void>(`/api/comps/${id}`, dto, this.opts));
  }
  deleteComp(id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(`/api/comps/${id}`, this.opts));
  }
  reorder(items: CompOrder[]): Promise<void> {
    return firstValueFrom(this.http.patch<void>('/api/comps/reorder', items, this.opts));
  }

  // Conditions
  listConditions(gameVersionId: number): Promise<ConditionGroup[]> {
    return firstValueFrom(this.http.get<ConditionGroup[]>(`/api/conditions?gameVersionId=${gameVersionId}`, this.opts));
  }
  createCondition(dto: ConditionWrite): Promise<{ id: number }> {
    return firstValueFrom(this.http.post<{ id: number }>('/api/conditions', dto, this.opts));
  }
  deleteCondition(id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(`/api/conditions/${id}`, this.opts));
  }

  // Early boards
  listEarlyBoards(gameVersionId: number): Promise<EarlyBoard[]> {
    return firstValueFrom(this.http.get<EarlyBoard[]>(`/api/early-boards?gameVersionId=${gameVersionId}`, this.opts));
  }
  getEarlyBoard(id: number): Promise<EarlyBoard> {
    return firstValueFrom(this.http.get<EarlyBoard>(`/api/early-boards/${id}`, this.opts));
  }
  createEarlyBoard(dto: EarlyBoardWrite): Promise<{ id: number }> {
    return firstValueFrom(this.http.post<{ id: number }>('/api/early-boards', dto, this.opts));
  }
  updateEarlyBoard(id: number, dto: EarlyBoardWrite): Promise<void> {
    return firstValueFrom(this.http.put<void>(`/api/early-boards/${id}`, dto, this.opts));
  }
  deleteEarlyBoard(id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(`/api/early-boards/${id}`, this.opts));
  }

  // Holdings
  listHoldings(gameVersionId: number): Promise<Holding[]> {
    return firstValueFrom(this.http.get<Holding[]>(`/api/holdings?gameVersionId=${gameVersionId}`, this.opts));
  }
  saveHoldings(dto: HoldingsWrite): Promise<void> {
    return firstValueFrom(this.http.put<void>('/api/holdings', dto, this.opts));
  }
}
