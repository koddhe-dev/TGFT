import { Routes } from '@angular/router';
import { adminGuard, authGuard, contributorGuard } from './core/auth.guard';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'builder' },
  {
    path: 'login',
    loadComponent: () => import('./features/auth/login-page').then((m) => m.LoginPage),
  },
  {
    path: 'builder',
    canActivate: [authGuard],
    loadComponent: () =>
      import('./features/builder/builder-page').then((m) => m.BuilderPage),
  },
  {
    path: 'training',
    canActivate: [authGuard],
    loadComponent: () => import('./features/training/training-home').then((m) => m.TrainingHome),
  },
  {
    path: 'training/solo',
    canActivate: [authGuard],
    loadComponent: () => import('./features/training/solo-page').then((m) => m.SoloPage),
  },
  {
    path: 'training/1v1',
    canActivate: [authGuard],
    loadComponent: () => import('./features/training/duel-page').then((m) => m.DuelPage),
  },
  {
    path: 'comps',
    canActivate: [authGuard],
    loadComponent: () => import('./features/comps/comps-tierlist').then((m) => m.CompsTierlist),
  },
  {
    path: 'comps/conditions',
    canActivate: [authGuard],
    loadComponent: () => import('./features/comps/conditions-view').then((m) => m.ConditionsView),
  },
  {
    path: 'comps/early',
    canActivate: [authGuard],
    loadComponent: () => import('./features/comps/early-view').then((m) => m.EarlyView),
  },
  {
    path: 'comps/early/new',
    canActivate: [contributorGuard],
    loadComponent: () => import('./features/comps/early-editor').then((m) => m.EarlyEditor),
  },
  {
    path: 'comps/early/:id/edit',
    canActivate: [contributorGuard],
    loadComponent: () => import('./features/comps/early-editor').then((m) => m.EarlyEditor),
  },
  {
    path: 'comps/new',
    canActivate: [contributorGuard],
    loadComponent: () => import('./features/comps/comp-editor').then((m) => m.CompEditor),
  },
  {
    path: 'comps/:id/edit',
    canActivate: [contributorGuard],
    loadComponent: () => import('./features/comps/comp-editor').then((m) => m.CompEditor),
  },
  {
    path: 'comps/:id',
    canActivate: [authGuard],
    loadComponent: () => import('./features/comps/comp-guide').then((m) => m.CompGuide),
  },
  {
    path: 'tierlist',
    pathMatch: 'full',
    redirectTo: 'tierlist/augments',
  },
  {
    path: 'tierlist/augments',
    canActivate: [authGuard],
    loadComponent: () => import('./features/tierlists/augment-tierlist').then((m) => m.AugmentTierlist),
  },
  {
    path: 'tierlist/items',
    canActivate: [authGuard],
    loadComponent: () => import('./features/tierlists/item-tierlist').then((m) => m.ItemTierlist),
  },
  {
    path: 'spotcheck',
    pathMatch: 'full',
    canActivate: [authGuard],
    loadComponent: () => import('./features/spotcheck/spotcheck-list').then((m) => m.SpotcheckList),
  },
  {
    path: 'spotcheck/new',
    canActivate: [contributorGuard],
    loadComponent: () => import('./features/spotcheck/spotcheck-create').then((m) => m.SpotcheckCreate),
  },
  {
    path: 'spotcheck/:id',
    canActivate: [authGuard],
    loadComponent: () => import('./features/spotcheck/spotcheck-play').then((m) => m.SpotcheckPlay),
  },
  {
    path: 'admin/users',
    canActivate: [adminGuard],
    loadComponent: () => import('./features/admin/admin-users').then((m) => m.AdminUsers),
  },
  { path: '**', redirectTo: 'builder' },
];
