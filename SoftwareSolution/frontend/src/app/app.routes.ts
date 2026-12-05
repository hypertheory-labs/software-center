import { Routes } from '@angular/router';
import { signedInGuard } from './areas/auth/signed-in-guard';
import { Home } from './home';

export const routes: Routes = [
  { path: '', pathMatch: 'full', component: Home },
  {
    path: 'vendors',
    canActivate: [signedInGuard],
    loadChildren: () => import('./areas/vendors/vendors-routes'),
  },
  {
    path: 'catalog',
    canActivate: [signedInGuard],
    loadChildren: () => import('./areas/catalog/catalog-routes'),
  },
  {
    path: 'me',
    canActivate: [signedInGuard],
    loadComponent: () => import('./areas/intents/my-page').then((m) => m.MyPage),
  },
  {
    path: 'people',
    canActivate: [signedInGuard],
    loadChildren: () => import('./areas/people/people-routes'),
  },
];
