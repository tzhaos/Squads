import type { WebToNativeMessage } from './types';

declare global {
  interface Window {
    chrome?: {
      webview?: {
        postMessage: (message: WebToNativeMessage) => void;
        addEventListener: (
          type: 'message',
          listener: (event: MessageEvent) => void,
        ) => void;
        removeEventListener: (
          type: 'message',
          listener: (event: MessageEvent) => void,
        ) => void;
      };
    };
  }
}

export {};
