import { Routes } from '@angular/router';
import { VendorsApi } from '../vendors/vendors-api';
import { vendorsStore } from '../vendors/vendors-store';
import { CatalogApi } from './catalog-api';
import { CatalogPage } from './catalog-page';
import { catalogStore } from './catalog-store';

export default [
  {
    path: '',
    providers: [
      catalogStore,
      { provide: CatalogApi, useClass: CatalogApi },
      // Its own copy of the vendor list. Both copies hear the same events.
      vendorsStore,
      { provide: VendorsApi, useClass: VendorsApi },
    ],
    component: CatalogPage,
  },
] satisfies Routes;
