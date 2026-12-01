import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

/** Landing for the positioning trainer: pick Solo (sandbox) or 1v1 (realtime). */
@Component({
  selector: 'app-training-home',
  imports: [RouterLink],
  templateUrl: './training-home.html',
  styleUrl: './training-home.scss',
})
export class TrainingHome {}
