import { authEffectEvents } from './auth-events';
import { signalStoreFeature, withState } from '@ngrx/signals';
import { on, withReducer } from '@ngrx/signals/events';
import { User } from './auth-api';

type AuthState = {
  user: User | null;
};

export function withAuthReducers() {
  return signalStoreFeature(
    withState<AuthState>({
      user: null,
    }),
    withReducer(
      on(authEffectEvents.loginSucceeded, ({ payload }) => ({
        user: { ...payload },
      })),
      on(authEffectEvents.logoutSucceeded, () => ({ user: null })),
    ),
  );
}
