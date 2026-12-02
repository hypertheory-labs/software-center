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
