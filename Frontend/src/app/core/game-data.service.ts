import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { GameData } from './models';

/** Reads the current-set game-data cache from the API. */
@Injectable({ providedIn: 'root' })
export class GameDataService {
  private readonly http = inject(HttpClient);

  /** Dev requests go through the Angular proxy (/api -> API); prod is same-origin.
   *  Emits null when the API replies 204 (no set synced yet). */
  getCurrent(): Observable<GameData | null> {
    return this.http.get<GameData | null>('/api/game-data');
  }
}
