import { Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { GameDataStore } from '../../core/game-data-store';
import { imageUrl } from '../../core/image-url';
import { AugmentCard } from './augment-card';
import { SpotcheckService } from './spotcheck.service';
import { SpotcheckDetail, SpotcheckJustifications, STAGE_LABEL } from './spotcheck.models';

/**
 * Play a spot (ADR 0011 §6): see the board image + stage + the 3 first-choice cards, optionally reroll
 * a slot (reveals the second choice or "reroll inconnu"), pick one augment, justify, validate. Only
 * AFTER validating do the justifications appear — author first, then everyone — so the debate can start.
 */
@Component({
  selector: 'app-spotcheck-play',
  imports: [RouterLink, AugmentCard],
  template: `
    <section class="sc-play">
      <a class="back" routerLink="/spotcheck">← Tous les spots</a>

      @if (error()) {
        <p class="msg error">{{ error() }}</p>
      } @else if (!spot()) {
        <p class="msg">Chargement…</p>
      } @else {
        <header class="sc-header">
          <span class="stage">{{ stageLabel(spot()!.stage) }}</span>
          <h1>{{ spot()!.title || 'Spotcheck' }}</h1>
          @if (spot()!.prompt) { <p class="prompt">{{ spot()!.prompt }}</p> }
          @if (spot()!.isOwner) {
            <button type="button" class="del" (click)="remove()" [disabled]="deleting()">
              {{ deleting() ? 'Suppression…' : 'Supprimer ce spot' }}
            </button>
          }
        </header>

        <!-- Spot images -->
        <div class="shots">
          @for (im of spot()!.images; track im) {
            <img [src]="img(im)" alt="Situation du spot" />
          }
        </div>

        @if (!results() || editing()) {
          <!-- Play form -->
          <h2 class="section-title">{{ editing() ? 'Modifier ta réponse' : 'Ton choix' }}</h2>
          <div class="slots">
            @for (slot of spot()!.slots; track slot.slotIndex) {
              <div class="slot">
                <div class="pick" (click)="choose(slot.first.augmentId)">
                  <app-augment-card
                    [augment]="slot.first"
                    [selectable]="true"
                    [selected]="chosen() === slot.first.augmentId" />
                </div>

                @if (!revealed().has(slot.slotIndex)) {
                  <button type="button" class="reroll" (click)="reveal(slot.slotIndex)">↻ Reroll</button>
                } @else if (slot.second) {
                  <div class="pick reroll-slot" (click)="choose(slot.second.augmentId)">
                    <span class="reroll-tag">Reroll</span>
                    <app-augment-card
                      [augment]="slot.second"
                      [selectable]="true"
                      [selected]="chosen() === slot.second.augmentId" />
                  </div>
                } @else {
                  <div class="reroll-unknown">Reroll inconnu — l'auteur n'a pas renseigné ce choix.</div>
                }
              </div>
            }
          </div>

          <div class="justif">
            <label>Ta justification</label>
            <textarea rows="3" [value]="justification()" (input)="justification.set($any($event.target).value)"
              placeholder="Pourquoi ce pick ?"></textarea>
          </div>

          @if (playError()) { <p class="msg error">{{ playError() }}</p> }
          <div class="form-actions">
            <button class="btn btn-gold" (click)="submit()" [disabled]="submitting()">
              {{ submitting() ? 'Envoi…' : (editing() ? 'Enregistrer' : 'Valider mon choix') }}
            </button>
            @if (editing()) {
              <button class="btn" (click)="cancelEdit()" [disabled]="submitting()">Annuler</button>
            }
          </div>
        } @else {
          <!-- Post-play: justifications, author first -->
          <div class="results-head">
            <h2 class="section-title">Justifications</h2>
            <button type="button" class="btn" (click)="startEdit()">Modifier ma réponse</button>
          </div>
          <p class="debate-note">Aucune bonne réponse : compare les avis et débats-en (ici ou sur Discord).</p>

          <article class="just author">
            <span class="badge">Auteur</span>
            @if (results()!.author.chosenImagePath) {
              <img class="jicon" [src]="img(results()!.author.chosenImagePath)" [alt]="results()!.author.chosenName" />
            }
            <div>
              <p class="jhead"><strong>{{ results()!.author.userName || 'Auteur' }}</strong> → {{ results()!.author.chosenName }}</p>
              <p class="jtext">{{ results()!.author.justification }}</p>
            </div>
          </article>

          @for (j of results()!.others; track j.userName) {
            <article class="just">
              @if (j.chosenImagePath) { <img class="jicon" [src]="img(j.chosenImagePath)" [alt]="j.chosenName" /> }
              <div>
                <p class="jhead"><strong>{{ j.userName || 'Joueur' }}</strong> → {{ j.chosenName }}</p>
                <p class="jtext">{{ j.justification }}</p>
              </div>
            </article>
          }
          @if (results()!.others.length === 0) {
            <p class="msg">Personne d'autre n'a encore joué. Reviens plus tard pour le débat.</p>
          }
        }
      }
    </section>
  `,
  styles: [
    `
      .sc-play { max-width: 960px; margin: 0 auto; padding: 1.5rem; }
      .back { display: inline-block; margin-bottom: 0.75rem; color: var(--muted); }
      .msg { color: var(--muted); }
      .msg.error { color: var(--danger); }

      .sc-header { margin-bottom: 1rem; }
      .stage {
        display: inline-block; font-family: var(--font-display); font-weight: 600; font-size: 0.75rem;
        color: var(--gold); background: var(--gold-soft); padding: 0.15rem 0.6rem; border-radius: var(--r-pill);
        margin-bottom: 0.4rem;
      }
      .prompt { color: var(--text-dim); }

      .shots { display: flex; flex-wrap: wrap; gap: 0.75rem; margin-bottom: 1.5rem; }
      .shots img { max-width: 100%; border-radius: var(--r); border: 1px solid var(--line-2); }

      .section-title { margin: 1.5rem 0 0.5rem; font-size: 1.1rem; }
      .debate-note { color: var(--muted); font-size: 0.85rem; margin: 0 0 1rem; }

      .slots { display: grid; gap: 1rem; grid-template-columns: repeat(auto-fit, minmax(240px, 1fr)); }
      .slot { display: flex; flex-direction: column; gap: 0.6rem; }
      .pick { cursor: pointer; }
      .reroll {
        align-self: flex-start; font-family: var(--font-display); font-size: 0.82rem;
        padding: 0.35rem 0.9rem; border: 1px dashed var(--line-2); background: var(--panel-2);
        color: var(--text-dim); border-radius: var(--r-sm); cursor: pointer;
      }
      .reroll:hover { border-color: var(--gold-line); color: var(--gold); }
      .reroll-slot { position: relative; }
      .reroll-tag {
        display: inline-block; font-size: 0.68rem; color: var(--teal);
        text-transform: uppercase; letter-spacing: 0.1em; margin-bottom: 0.25rem;
      }
      .reroll-unknown {
        padding: 0.75rem; border: 1px dashed var(--line-2); border-radius: var(--r);
        color: var(--muted); font-size: 0.82rem; font-style: italic;
      }

      .justif { display: flex; flex-direction: column; gap: 0.4rem; margin: 1.25rem 0 1rem; }
      .justif label { font-weight: 600; font-size: 0.9rem; }
      .form-actions { display: flex; gap: 0.6rem; }
      .results-head { display: flex; justify-content: space-between; align-items: center; gap: 1rem; }
      .del {
        display: inline-block; margin-top: 0.5rem;
        background: none; border: 1px solid var(--danger-soft); color: var(--danger);
        font-size: 0.82rem; padding: 0.3rem 0.75rem; border-radius: var(--r-sm); cursor: pointer;
      }
      .del:hover { border-color: var(--danger); }

      .just {
        display: flex; gap: 0.75rem; align-items: flex-start;
        padding: 0.85rem; margin-bottom: 0.6rem;
        background: var(--panel); border: 1px solid var(--line-2); border-radius: var(--r);
      }
      .just.author { border-color: var(--gold-line); box-shadow: var(--glow-gold); }
      .badge {
        flex: 0 0 auto; align-self: center; font-size: 0.68rem; font-weight: 700; color: var(--tier-ink);
        background: var(--gold); padding: 0.15rem 0.5rem; border-radius: var(--r-pill);
      }
      .jicon { width: 42px; height: 42px; border-radius: var(--r-sm); object-fit: cover; }
      .jhead { margin: 0 0 0.2rem; font-size: 0.9rem; }
      .jtext { margin: 0; color: var(--text-dim); font-size: 0.86rem; white-space: pre-wrap; }
    `,
  ],
})
export class SpotcheckPlay {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly gameData = inject(GameDataStore);
  private readonly svc = inject(SpotcheckService);

  protected readonly spot = signal<SpotcheckDetail | null>(null);
  protected readonly results = signal<SpotcheckJustifications | null>(null);
  protected readonly revealed = signal<Set<number>>(new Set());
  protected readonly chosen = signal<number | null>(null);
  protected readonly justification = signal('');
  protected readonly submitting = signal(false);
  protected readonly editing = signal(false);
  protected readonly deleting = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly playError = signal<string | null>(null);
  protected readonly img = imageUrl;
  protected readonly stageLabel = (s: keyof typeof STAGE_LABEL) => STAGE_LABEL[s];

  private id = 0;

  constructor() {
    this.id = Number(this.route.snapshot.paramMap.get('id'));
    void this.load();
  }

  private async load(): Promise<void> {
    try {
      await this.gameData.ready();
      const detail = await this.svc.get(this.id);
      this.spot.set(detail);
      // Pre-fill the form with the caller's own attempt so re-editing keeps it.
      if (detail.myChosenAugmentId !== null) this.chosen.set(detail.myChosenAugmentId);
      if (detail.myJustification) this.justification.set(detail.myJustification);
      // Already played → jump straight to the debate view.
      if (detail.played) await this.loadResults();
    } catch {
      this.error.set('Spot introuvable.');
    }
  }

  private async loadResults(): Promise<void> {
    this.results.set(await this.svc.justifications(this.id));
  }

  protected reveal(slotIndex: number): void {
    this.revealed.update((s) => new Set(s).add(slotIndex));
  }

  protected choose(augmentId: number): void {
    this.chosen.set(augmentId);
  }

  /** Re-open the play form to change the answer; reveal every reroll so a previously-picked reroll shows. */
  protected startEdit(): void {
    this.editing.set(true);
    this.playError.set(null);
    this.revealed.set(new Set(this.spot()?.slots.map((s) => s.slotIndex) ?? []));
  }

  protected cancelEdit(): void {
    this.editing.set(false);
  }

  protected async submit(): Promise<void> {
    this.playError.set(null);
    if (this.chosen() === null) { this.playError.set('Choisis un augment.'); return; }
    if (!this.justification().trim()) { this.playError.set('Écris ta justification.'); return; }

    this.submitting.set(true);
    try {
      await this.svc.submit(this.id, { chosenAugmentId: this.chosen()!, justification: this.justification().trim() });
      await this.loadResults();
      this.editing.set(false);
    } catch {
      this.playError.set("Échec de l'envoi.");
    } finally {
      this.submitting.set(false);
    }
  }

  protected async remove(): Promise<void> {
    if (!confirm('Supprimer définitivement ce spot ?')) return;
    this.deleting.set(true);
    try {
      await this.svc.delete(this.id);
      await this.router.navigate(['/spotcheck']);
    } catch {
      this.error.set('Suppression impossible.');
      this.deleting.set(false);
    }
  }
}
