import { Routes } from '@angular/router';
import { PeopleApi } from './people-api';
import { PeoplePage } from './people-page';
import { peopleStore } from './people-store';

export default [
  {
    path: '',
    providers: [peopleStore, { provide: PeopleApi, useClass: PeopleApi }],
    component: PeoplePage,
  },
] satisfies Routes;
