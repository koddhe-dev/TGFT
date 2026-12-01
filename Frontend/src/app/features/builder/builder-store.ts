import { Injectable, effect, inject } from '@angular/core';
import { Router, ActivatedRoute } from '@angular/router';
import { GameDataStore } from '../../core/game-data-store';
import { BoardStore } from '../board/board-store';
import { encodeBoard } from '../board/board-url-codec';
import { boardFromParams } from '../board/board-resolver';

export type { TraitCount } from '../board/board-store';

/**
 * The builder's board: a {@link BoardStore} plus URL sync (ADR 0002). The full board state is a
 * pure function of the URL — decoded on load, re-encoded on every change (replaceUrl).
 */
@Injectable()
export class BuilderStore extends BoardStore {
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private inited = false;

  constructor() {
    super(inject(GameDataStore));

    // Decode the board from the URL once game data is available.
    effect(() => {
      const d = this.gameData.data();
      if (d && !this.inited) {
        const setNumber = this.gameData.setNumberFromLabel();
        const q = this.route.snapshot.queryParamMap;
        this.setBoard(boardFromParams(q.get('b'), q.get('a'), this.gameData, setNumber));
        this.inited = true;
      }
    });

    // Mirror the board into the URL after init.
    effect(() => {
      const board = this.board();
      if (this.inited) this.syncUrl();
      else void board;
    });
  }

  load(): void {
    this.gameData.load();
  }

  private syncUrl(): void {
    const { b, a } = encodeBoard(this.board());
    this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { b, a: a ?? null },
      replaceUrl: true,
    });
  }
}
