import { Routes } from '@angular/router';
import { VendorsApi } from './vendors-api';
import { VendorsPage } from './vendors-page';
import { vendorsStore } from './vendors-store';

export default [
  {
    path: '',
    providers: [vendorsStore, { provide: VendorsApi, useClass: VendorsApi }],
    component: VendorsPage,
  },
] satisfies Routes;
