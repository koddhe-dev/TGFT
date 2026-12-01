import { Component, effect, inject, signal } from '@angular/core';
import { Router, ActivatedRoute } from '@angular/router';
import { HttpClient } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { GameDataStore } from '../../core/game-data-store';
import { BoardStore } from '../board/board-store';
import { Board, BoardHover } from '../board/board';
import { Pool } from '../board/pool';
import { FaceOff } from '../board/face-off';
import { HoverTip } from '../board/hover-tip';
import { boardFromParams } from '../board/board-resolver';
import { encodeScenario } from '../board/board-url-codec';

/**
 * Solo positioning trainer (Prompt n°2, Solo): one player edits BOTH boards with no timer and no
 * server state. The whole situation (both boards) is encoded in the URL, so a bookmark reopens it.
 */
@Component({
  selector: 'app-solo-page',
  imports: [Board, Pool, FaceOff, HoverTip],
  templateUrl: './solo-page.html',
  styleUrl: './solo-page.scss',
})
export class SoloPage {
  protected readonly gameData = inject(GameDataStore);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly http = inject(HttpClient);

  protected readonly mine = new BoardStore(this.gameData);
  protected readonly opponent = new BoardStore(this.gameData);

  protected readonly hover = signal<BoardHover | null>(null);
  protected readonly copied = signal(false);
  protected readonly exportState = signal<'idle' | 'sending' | 'done' | 'error'>('idle');
  /** Toggle: edit both boards side by side, or view them face to face (combat orientation). */
  protected readonly combatView = signal(false);
  private inited = false;

  constructor() {
    this.gameData.load();

    // Decode both boards from the URL once game data is available.
    effect(() => {
      const d = this.gameData.data();
      if (d && !this.inited) {
        const setNumber = this.gameData.setNumberFromLabel();
        const q = this.route.snapshot.queryParamMap;
        this.mine.setBoard(boardFromParams(q.get('b'), q.get('a'), this.gameData, setNumber));
        this.opponent.setBoard(boardFromParams(q.get('eb'), q.get('ea'), this.gameData, setNumber));
        this.inited = true;
      }
    });

    // Mirror both boards into the URL after init.
    effect(() => {
      const m = this.mine.board();
      const o = this.opponent.board();
      if (this.inited) this.syncUrl();
      else void m, void o;
    });
  }

  private syncUrl(): void {
    const { b, a, eb, ea } = encodeScenario(this.mine.board(), this.opponent.board());
    this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { b, a: a ?? null, eb, ea: ea ?? null },
      replaceUrl: true,
    });
  }

  protected clearAll(): void {
    this.mine.clear();
    this.opponent.clear();
  }

  protected async copyLink(): Promise<void> {
    try {
      await navigator.clipboard.writeText(window.location.href);
      this.copied.set(true);
      setTimeout(() => this.copied.set(false), 1500);
    } catch {
      // Clipboard blocked (insecure context): the URL already reflects the scenario, so a manual
      // copy from the address bar still works.
    }
  }

  /** Ask the API to have the bot render both boards from this scenario URL and post them to Discord. */
  protected async exportDiscord(): Promise<void> {
    this.exportState.set('sending');
    try {
      await firstValueFrom(
        this.http.post(
          '/api/discord/export',
          { url: window.location.href, title: 'Scénario solo' },
          { withCredentials: true },
        ),
      );
      this.exportState.set('done');
    } catch {
      this.exportState.set('error');
    }
    setTimeout(() => this.exportState.set('idle'), 2500);
  }
}
