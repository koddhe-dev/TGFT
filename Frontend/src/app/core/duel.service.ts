import { Injectable, signal } from '@angular/core';
import { HubConnection, HubConnectionBuilder, HubConnectionState } from '@microsoft/signalr';

/** One side of a duel as seen in a snapshot. */
export interface PlayerView {
  username: string;
  b: string;
  a: string | null;
  ready: boolean;
}

/** Per-connection snapshot pushed by the server (You vs Opponent are relative to the recipient). */
export interface DuelSnapshot {
  code: string;
  phase: 'Waiting' | 'Preparation' | 'Scouting' | 'Reveal' | 'Cancelled';
  playerCount: number;
  remainingSeconds: number;
  scoutingSeconds: number;
  isCreator: boolean;
  you: PlayerView;
  opponent: PlayerView | null;
}

export interface ChatMsg {
  sender: string;
  text: string;
}
export interface VoteMsg {
  sender: string;
  winner: string;
}

/**
 * Thin client over the /hub/duel SignalR hub (Prompt n°2, 1v1). Exposes the server-pushed state as
 * signals; the page renders from them. The session cookie authenticates the connection (same origin).
 */
@Injectable({ providedIn: 'root' })
export class DuelService {
  private conn?: HubConnection;

  readonly snapshot = signal<DuelSnapshot | null>(null);
  readonly opponentBoard = signal<{ b: string; a: string | null } | null>(null);
  readonly timer = signal<number | null>(null);
  readonly chat = signal<ChatMsg[]>([]);
  readonly votes = signal<VoteMsg[]>([]);
  readonly cancelled = signal<string | null>(null);
  readonly error = signal<string | null>(null);
  readonly connected = signal(false);

  async connect(): Promise<void> {
    if (this.conn) return;
    const c = new HubConnectionBuilder().withUrl('/hub/duel').withAutomaticReconnect().build();
    c.on('GameState', (s: DuelSnapshot) => this.snapshot.set(s));
    c.on('OpponentBoard', (b: string, a: string | null) => this.opponentBoard.set({ b, a }));
    c.on('Timer', (r: number) => this.timer.set(r));
    c.on('Chat', (sender: string, text: string) => this.chat.update((m) => [...m, { sender, text }]));
    c.on('Vote', (sender: string, winner: string) => this.votes.update((v) => [...v, { sender, winner }]));
    c.on('Cancelled', (reason: string) => this.cancelled.set(reason));
    c.on('ErrorMessage', (msg: string) => this.error.set(msg));
    c.onclose(() => this.connected.set(false));
    await c.start();
    this.conn = c;
    this.connected.set(true);
  }

  create(): Promise<string | null> {
    return this.conn!.invoke<string | null>('Create');
  }
  join(code: string): Promise<void> {
    return this.conn!.invoke('Join', code);
  }
  updateBoard(b: string, a: string | null): void {
    if (this.conn?.state === HubConnectionState.Connected) void this.conn.invoke('UpdateBoard', b, a);
  }
  ready(): Promise<void> {
    return this.conn!.invoke('Ready');
  }
  setDuration(seconds: number): void {
    if (this.conn?.state === HubConnectionState.Connected) void this.conn.invoke('SetDuration', seconds);
  }
  sendChat(text: string): Promise<void> {
    return this.conn!.invoke('SendChat', text);
  }
  vote(winner: string): Promise<void> {
    return this.conn!.invoke('Vote', winner);
  }
  requestReplay(): Promise<void> {
    return this.conn!.invoke('RequestReplay');
  }

  /** Clear per-game signals (keeps the connection for a new game). */
  resetGame(): void {
    this.snapshot.set(null);
    this.opponentBoard.set(null);
    this.timer.set(null);
    this.chat.set([]);
    this.votes.set([]);
    this.cancelled.set(null);
    this.error.set(null);
  }

  async disconnect(): Promise<void> {
    try {
      await this.conn?.invoke('Leave');
    } catch {
      /* connection may already be gone */
    }
    try {
      await this.conn?.stop();
    } catch {
      /* ignore */
    }
    this.conn = undefined;
    this.connected.set(false);
    this.resetGame();
  }
}
