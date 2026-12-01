import { Component, HostListener, OnDestroy, computed, effect, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { GameDataStore } from '../../core/game-data-store';
import { AuthService } from '../../core/auth.service';
import { DuelService } from '../../core/duel.service';
import { BoardStore } from '../board/board-store';
import { Board, BoardHover } from '../board/board';
import { Pool } from '../board/pool';
import { FaceOff } from '../board/face-off';
import { HoverTip } from '../board/hover-tip';
import { boardFromParams } from '../board/board-resolver';
import { encodeBoard } from '../board/board-url-codec';

type ScoutView = 'mine' | 'opponent';

/**
 * 1v1 positioning duel (Prompt n°2). Server-authoritative phases/timer over SignalR; boards reuse
 * the shared components. Local board edits are pushed to the server, which relays them live to the
 * opponent for scouting.
 */
@Component({
  selector: 'app-duel-page',
  imports: [Board, Pool, FaceOff, HoverTip, RouterLink],
  templateUrl: './duel-page.html',
  styleUrl: './duel-page.scss',
})
export class DuelPage implements OnDestroy {
  protected readonly gameData = inject(GameDataStore);
  protected readonly duel = inject(DuelService);
  protected readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);

  protected readonly mine = new BoardStore(this.gameData);
  protected readonly opponent = new BoardStore(this.gameData);

  protected readonly hover = signal<BoardHover | null>(null);
  protected readonly joinCode = signal('');
  protected readonly chatInput = signal('');
  protected readonly scoutView = signal<ScoutView>('mine');
  protected readonly replayRequested = signal(false);

  protected readonly snapshot = this.duel.snapshot;
  protected readonly phase = computed(() => this.duel.snapshot()?.phase ?? null);
  protected readonly canCreate = computed(() => this.auth.hasRole('Contributeur'));
  protected readonly inviteLink = computed(() => {
    const code = this.duel.snapshot()?.code;
    return code ? `${location.origin}/training/1v1?code=${code}` : '';
  });

  private prevPhase: string | null = null;
  private preload: { b: string | null; a: string | null } | null = null;
  private appliedPreload = false;

  constructor() {
    this.gameData.load();

    const q = this.route.snapshot.queryParamMap;
    const codeParam = q.get('code');
    if (codeParam) this.joinCode.set(codeParam);
    if (q.get('b')) this.preload = { b: q.get('b'), a: q.get('a') };

    void this.init(codeParam);

    // Push my board edits to the server (relayed live to the opponent).
    effect(() => {
      const board = this.mine.board();
      const ph = this.phase();
      if (ph === 'Preparation' || ph === 'Scouting') {
        const enc = encodeBoard(board);
        this.duel.updateBoard(enc.b, enc.a ?? null);
      }
    });

    // Opponent's live moves during preparation/scouting.
    effect(() => {
      const ob = this.duel.opponentBoard();
      if (ob) this.opponent.setBoard(boardFromParams(ob.b, ob.a, this.gameData, this.setNumber()));
    });

    // React to server snapshots: seed boards on phase transitions (join / scouting / reveal / replay).
    effect(() => {
      const s = this.duel.snapshot();
      if (!s) return;
      const setNumber = this.setNumber();
      if (s.opponent) {
        this.opponent.setBoard(boardFromParams(s.opponent.b, s.opponent.a, this.gameData, setNumber));
      }
      if (s.phase !== this.prevPhase) {
        if (s.phase === 'Preparation') {
          if (this.preload && !this.appliedPreload) {
            this.mine.setBoard(boardFromParams(this.preload.b, this.preload.a, this.gameData, setNumber));
            this.appliedPreload = true;
          } else {
            this.mine.setBoard(boardFromParams(s.you.b, s.you.a, this.gameData, setNumber));
          }
          this.replayRequested.set(false);
          this.scoutView.set('mine');
        }
        this.prevPhase = s.phase;
      }
    });
  }

  private setNumber(): number {
    return this.gameData.setNumberFromLabel();
  }

  private async init(codeParam: string | null): Promise<void> {
    await this.duel.connect();
    if (codeParam) await this.duel.join(codeParam);
  }

  protected async create(): Promise<void> {
    this.duel.error.set(null);
    await this.duel.create();
  }

  protected async join(): Promise<void> {
    const code = this.joinCode().trim();
    if (code) await this.duel.join(code);
  }

  protected ready(): void {
    void this.duel.ready();
  }

  protected onDuration(e: Event): void {
    this.duel.setDuration(Number((e.target as HTMLSelectElement).value));
  }

  /** Hold SPACE during scouting to peek at the opponent; release to return to your board. */
  @HostListener('window:keydown', ['$event'])
  protected onKeyDown(e: KeyboardEvent): void {
    if (e.code === 'Space' && this.phase() === 'Scouting') {
      e.preventDefault();
      this.scoutView.set('opponent');
    }
  }

  @HostListener('window:keyup', ['$event'])
  protected onKeyUp(e: KeyboardEvent): void {
    if (e.code === 'Space' && this.phase() === 'Scouting') {
      e.preventDefault();
      this.scoutView.set('mine');
    }
  }

  protected sendChat(): void {
    const text = this.chatInput().trim();
    if (text) {
      void this.duel.sendChat(text);
      this.chatInput.set('');
    }
  }

  protected vote(winner: string): void {
    void this.duel.vote(winner);
  }

  protected requestReplay(): void {
    this.replayRequested.set(true);
    void this.duel.requestReplay();
  }

  protected async copyInvite(): Promise<void> {
    try {
      await navigator.clipboard.writeText(this.inviteLink());
    } catch {
      /* clipboard blocked; the link is shown for manual copy */
    }
  }

  protected onChatInput(e: Event): void {
    this.chatInput.set((e.target as HTMLInputElement).value);
  }
  protected onJoinInput(e: Event): void {
    this.joinCode.set((e.target as HTMLInputElement).value);
  }

  ngOnDestroy(): void {
    void this.duel.disconnect();
  }
}
