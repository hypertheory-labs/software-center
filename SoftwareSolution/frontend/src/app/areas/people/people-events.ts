import { type } from '@ngrx/signals';
import { eventGroup } from '@ngrx/signals/events';
import { Role } from '../auth/auth-api';
import { Person } from './people-api';

export const peopleEvents = eventGroup({
  source: 'People',
  events: {
    opened: type<void>(),
    lookedAgain: type<void>(),
    roleChosen: type<{ person: Person; role: Role }>(),
  },
});

export const peopleEffectEvents = eventGroup({
  source: 'People Effect Events',
  events: {
    loaded: type<Person[]>(),
    loadFailed: type<{ error: unknown }>(),
    changed: type<Person>(),
    changeFailed: type<{ person: Person; error: unknown }>(),
  },
});
