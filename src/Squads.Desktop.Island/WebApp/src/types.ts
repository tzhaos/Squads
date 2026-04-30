export type IslandState = 'collapsed' | 'hover' | 'expanded';

export type SessionStatus = 'Needs You' | 'Running' | 'Idle' | 'Done' | 'Issues' | string;

export interface Session {
  id: string;
  title: string;
  currentAction?: string | null;
  agent: string;
  host: string;
  status: SessionStatus;
}

export type NativeToWebMessage =
  | { type: 'sessions:update'; sessions: Session[] }
  | { type: 'island:hover' }
  | { type: 'island:collapse' };

export type WebToNativeMessage =
  | { type: 'web:ready' }
  | { type: 'island:stateChanged'; state: IslandState; width: number; height: number }
  | { type: 'session:activate'; id: string };
