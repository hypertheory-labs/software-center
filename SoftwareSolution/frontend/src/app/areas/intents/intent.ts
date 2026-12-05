/** Something this person asked for, as the BFF tells it. */
export type Intent = {
  id: string;
  kind: string;
  ask: unknown;
  status: 'pending' | 'accepted' | 'declined';
  reason: string | null;
  made: string | null;
  existing: string | null;
  requestedAt: string;
  decidedAt: string | null;
  /** Still pending, and it has been for longer than it should. */
  late: boolean;
};

/**
 * The same, with what only this browser knows:
 * - sending: no answer from the BFF yet
 * - unsure: we couldn't tell whether the BFF got it. Sending it again is safe: same id.
 * - refused: the BFF wouldn't record it, so there's nothing to wait for
 */
export type MyIntent = Omit<Intent, 'status'> & {
  status: Intent['status'] | 'sending' | 'unsure' | 'refused';
};

const isDecided = (intent: MyIntent) =>
  intent.status === 'accepted' || intent.status === 'declined';

/**
 * Two accounts of one intent: which to keep. They can arrive out of order ("pending", the reply
 * to our POST, can land after the stream says "accepted"), but a decided intent never changes.
 */
export function settle(mine: MyIntent | undefined, theirs: Intent): MyIntent {
  return mine && isDecided(mine) ? mine : theirs;
}

/** Which kinds each page is about. Every kind is on your own page. */
export const aboutVendors = ['add-vendor', 'remove-vendor'];
export const aboutTheCatalog = ['propose-item', 'review-item', 'retire-item'];
export const aboutPeople = ['change-role'];

/** What they asked for, in words: "Put Rider 2026.2 in the catalog". */
export function describe(intent: MyIntent): string {
  switch (intent.kind) {
    case 'add-vendor': {
      const { name, url } = intent.ask as { name: string; url: string };
      return `Add ${name} (${url})`;
    }
    case 'propose-item': {
      const { name, release } = intent.ask as { name: string; release: string };
      return `Put ${name} ${release} in the catalog`;
    }
    case 'review-item': {
      const { approve, name } = intent.ask as { approve: boolean; name: string };
      return `${approve ? 'Approve' : 'Turn down'} ${name}`;
    }
    case 'retire-item':
      return `Retire ${(intent.ask as { name: string }).name}`;
    case 'remove-vendor':
      return `Remove ${(intent.ask as { name: string }).name}`;
    case 'change-role': {
      const { name, role } = intent.ask as { name: string; role: string };
      return `Make ${name} a ${role.toLowerCase()}`;
    }
    default:
      return intent.kind;
  }
}
