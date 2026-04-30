import React, { useEffect, useMemo, useRef, useState } from 'react';
import { AnimatePresence, motion } from 'motion/react';
import { cn } from '../lib/utils';
import type { IslandState, NativeToWebMessage, Session, SessionStatus, WebToNativeMessage } from '../types';

const collapsedSize = { width: 400, height: 48 };
const hoverSize = { width: 440, height: 68 };
const expandedWidth = 760;
const expandedMaxHeight = 800;
const baseAssetUrl = import.meta.env.BASE_URL;

function postToNative(message: WebToNativeMessage) {
  window.chrome?.webview?.postMessage(message);
}

function cleanAction(action?: string | null) {
  return action?.replace(/`/g, '') ?? '';
}

function statusColor(status: SessionStatus) {
  switch (status) {
    case 'Needs You':
      return 'bg-amber-500';
    case 'Running':
      return 'bg-blue-500';
    case 'Issues':
      return 'bg-rose-500';
    default:
      return 'bg-zinc-500';
  }
}

function statusTextColor(status: SessionStatus) {
  return status === 'Needs You' ? 'text-amber-500' : 'text-zinc-400';
}

function agentIcon(agent: string) {
  if (agent === 'Codex') {
    return `${baseAssetUrl}assets/icon_codex.png`;
  }

  if (agent === 'Claude Code') {
    return `${baseAssetUrl}assets/icon_claude.png`;
  }

  return null;
}

function AgentAvatar({ agent }: { agent: string }) {
  const icon = agentIcon(agent);
  if (icon) {
    return (
      <img
        alt=""
        className="h-7 w-7 object-contain"
        draggable={false}
        src={icon}
      />
    );
  }

  return (
    <div className="flex h-7 w-7 items-center justify-center rounded-md bg-white/[0.06] font-mono text-[11px] font-semibold text-zinc-300">
      {agent.slice(0, 2)}
    </div>
  );
}

export const DynamicIsland: React.FC = () => {
  const [islandState, setIslandState] = useState<IslandState>('collapsed');
  const [sessions, setSessions] = useState<Session[]>([]);
  const expandedContentRef = useRef<HTMLDivElement>(null);
  const [expandedHeight, setExpandedHeight] = useState(90);

  const activeSession = useMemo(
    () => sessions.find(session => session.status === 'Needs You') ?? sessions[0],
    [sessions],
  );
  const isExpanded = islandState === 'expanded';

  useEffect(() => {
    const onContextMenu = (event: MouseEvent) => {
      event.preventDefault();
    };

    const onMessage = (event: MessageEvent<NativeToWebMessage>) => {
      const message = event.data;
      if (!message || typeof message !== 'object') {
        return;
      }

      if (message.type === 'sessions:update') {
        setSessions(message.sessions ?? []);
        if ((message.sessions?.length ?? 0) === 0) {
          setIslandState('collapsed');
        }
      }

      if (message.type === 'island:hover') {
        setIslandState(current => current === 'expanded' ? current : 'hover');
      }

      if (message.type === 'island:collapse') {
        setIslandState('collapsed');
      }
    };

    window.addEventListener('contextmenu', onContextMenu);
    window.chrome?.webview?.addEventListener('message', onMessage);
    postToNative({ type: 'web:ready' });

    return () => {
      window.removeEventListener('contextmenu', onContextMenu);
      window.chrome?.webview?.removeEventListener('message', onMessage);
    };
  }, []);

  useEffect(() => {
    if (!expandedContentRef.current) {
      return;
    }

    const updateHeight = () => {
      const measuredHeight = expandedContentRef.current?.scrollHeight ?? collapsedSize.height;
      setExpandedHeight(Math.min(expandedMaxHeight, Math.max(collapsedSize.height, measuredHeight)));
    };

    updateHeight();
    const observer = new ResizeObserver(updateHeight);
    observer.observe(expandedContentRef.current);
    return () => observer.disconnect();
  }, [sessions, isExpanded]);

  useEffect(() => {
    const size = islandState === 'expanded'
      ? { width: expandedWidth, height: expandedHeight }
      : islandState === 'hover'
        ? hoverSize
        : collapsedSize;

    postToNative({
      type: 'island:stateChanged',
      state: islandState,
      width: size.width,
      height: size.height,
    });
  }, [expandedHeight, islandState]);

  if (!activeSession) {
    return null;
  }

  return (
    <div className="fixed inset-0 z-50 flex justify-center overflow-hidden bg-[#050505]">
      <motion.div
        animate={{
          borderRadius: 18,
          height: isExpanded ? expandedHeight : islandState === 'hover' ? hoverSize.height : collapsedSize.height,
          width: isExpanded ? expandedWidth : islandState === 'hover' ? hoverSize.width : collapsedSize.width,
        }}
        className="relative mx-auto flex origin-top flex-col overflow-hidden bg-[#050505] text-white"
        initial={false}
        onClick={() => {
          if (!isExpanded) {
            setIslandState('expanded');
          }
        }}
        onMouseEnter={() => {
          if (!isExpanded) {
            setIslandState('hover');
          }
        }}
        onMouseLeave={() => {
          if (!isExpanded) {
            setIslandState('collapsed');
          }
        }}
        style={{ cursor: isExpanded ? 'default' : 'pointer' }}
        transition={{ type: 'spring', stiffness: 350, damping: 30, mass: 1 }}
      >
        <div className="pointer-events-none absolute left-0 right-0 top-0 z-30 h-0.5 bg-[#050505]" />
        <motion.div
          animate={{ opacity: isExpanded ? 0 : 1 }}
          className="absolute left-0 right-0 top-0 z-20 flex w-full shrink-0 items-start gap-3 px-4 pt-[10px]"
          initial={false}
          style={{ pointerEvents: isExpanded ? 'none' : 'auto' }}
          transition={{ duration: 0.15 }}
        >
          <div className="flex h-7 w-7 shrink-0 items-center justify-center rounded-lg bg-transparent">
            <AgentAvatar agent={activeSession.agent} />
          </div>

          <div className="flex min-w-0 flex-1 flex-col pt-0.5">
            <div className="flex h-6 w-full items-center justify-between">
              <span className="truncate text-[14px] font-semibold leading-tight text-zinc-100">
                {activeSession.title}
              </span>

              <div className="ml-3 flex shrink-0 items-center gap-1.5">
                <div className={cn('h-2 w-2 rounded-full', statusColor(activeSession.status))} />
                <span className={cn('text-[13px] font-medium', statusTextColor(activeSession.status))}>
                  {activeSession.status}
                </span>
              </div>
            </div>

            <motion.div
              animate={{ opacity: islandState === 'hover' && !isExpanded ? 1 : 0 }}
              className="mt-0.5 flex h-5 items-center overflow-hidden pr-4"
              initial={false}
              transition={{ duration: 0.2 }}
            >
              <span className="block truncate text-[13px] leading-tight text-zinc-400">
                {cleanAction(activeSession.currentAction)}
              </span>
            </motion.div>
          </div>
        </motion.div>

        <AnimatePresence>
          {isExpanded && (
            <motion.div
              animate={{ opacity: 1 }}
              className="relative z-10 flex w-full flex-col bg-[#050505]"
              exit={{ opacity: 0 }}
              initial={{ opacity: 0 }}
              ref={expandedContentRef}
              transition={{ duration: 0.2, delay: 0.05 }}
            >
              <div className="scrollbar-hide w-full overflow-y-auto px-3 py-3" style={{ maxHeight: expandedMaxHeight }}>
                <div className="flex flex-col gap-1">
                  {sessions.map(session => (
                    <button
                      className="group flex cursor-pointer items-center justify-between gap-4 rounded-[14px] border-0 bg-transparent px-3 py-3 text-left transition-colors hover:bg-white/[0.06]"
                      key={session.id}
                      onClick={event => {
                        event.stopPropagation();
                        postToNative({ type: 'session:activate', id: session.id });
                      }}
                      type="button"
                    >
                      <div className="flex min-w-0 flex-1 items-center gap-3">
                        <div className="flex h-7 w-7 shrink-0 items-center justify-center rounded-lg bg-transparent">
                          <AgentAvatar agent={session.agent} />
                        </div>
                        <div className="flex min-w-0 flex-col pr-2">
                          <div className="truncate text-[14px] font-medium leading-tight text-zinc-100 transition-colors group-hover:text-white">
                            {session.title}
                          </div>
                          {session.currentAction && (
                            <div className="mt-1 truncate text-[12px] text-zinc-400 transition-colors group-hover:text-zinc-300">
                              {cleanAction(session.currentAction)}
                            </div>
                          )}
                        </div>
                      </div>

                      <div className="flex shrink-0 items-center justify-end gap-4 pr-2">
                        {session.host && (
                          <div className="max-w-[154px] truncate rounded-md border border-white/10 bg-white/5 px-2 py-0.5 text-[11px] font-medium text-zinc-300">
                            {session.host}
                          </div>
                        )}
                        <div className="flex min-w-[76px] shrink-0 items-center justify-end gap-1.5">
                          <div className={cn('h-2 w-2 shrink-0 rounded-full', statusColor(session.status))} />
                          <span className={cn('shrink-0 text-[13px] font-medium', statusTextColor(session.status))}>
                            {session.status}
                          </span>
                        </div>
                      </div>
                    </button>
                  ))}
                </div>
              </div>
            </motion.div>
          )}
        </AnimatePresence>
      </motion.div>
    </div>
  );
};
