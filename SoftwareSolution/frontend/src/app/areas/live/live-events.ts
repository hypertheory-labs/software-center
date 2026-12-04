import { type } from '@ngrx/signals';
import { eventGroup } from '@ngrx/signals/events';
import { Intent } from '../intents/intent';

/** What the BFF says on its event stream. They can arrive in any order. */
export const liveEvents = eventGroup({
  source: 'Live Updates',
  events: {
    /** We're live from now on. Whatever we missed isn't coming, so look again. */
    subscribed: type<void>(),
    /** The whole intent, because a decided one never changes. */
    intentDecided: type<Intent>(),
    /** Still pending, but it's late, or it isn't any more. */
    intentChanged: type<Intent>(),
    /** Only the version, because the list will change again. */
    vendorsChanged: type<{ version: number }>(),
    /** Only which item, because it can change again and not everyone may see it. */
    catalogChanged: type<{ itemId: string; version: number }>(),
    /** What we can do has changed. Not what to, because it can change again: look. */
    roleChanged: type<{ version: number }>(),
    /** Nothing is arriving. We're trying to reconnect. */
    lost: type<void>(),
  },
});
