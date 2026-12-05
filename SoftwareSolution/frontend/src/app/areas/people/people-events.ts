import { type } from '@ngrx/signals';
import { eventGroup } from '@ngrx/signals/events';
import { Person } from './people-api';

export const peopleEvents = eventGroup({
  source: 'People',
  events: {
    opened: type<void>(),
    lookedAgain: type<void>(),
  },
});

export const peopleEffectEvents = eventGroup({
  source: 'People Effect Events',
  events: {
    loaded: type<Person[]>(),
    loadFailed: type<{ error: unknown }>(),
  },
});
