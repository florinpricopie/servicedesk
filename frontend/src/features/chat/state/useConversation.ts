import { useCallback, useRef, useState } from 'react';
import { displayError } from '../../../shared/utils/errors';
import { listMessages } from '../api/listMessages';
import { sendMessage } from '../api/sendMessage';
import { mergeMessages } from '../model/reconciliation';
import type { Message } from '../types';

export function useConversation() {
  const [messages, setMessages] = useState<Message[]>([]);
  const [draft, setDraft] = useState('');
  const [sending, setSending] = useState(false);
  const [loadError, setLoadError] = useState('');
  const [sendError, setSendError] = useState('');
  const activeTicket = useRef<number | null>(null);
  const generation = useRef(0);
  const selectionVersion = useRef(0);
  const draftVersion = useRef(0);

  const clearError = useCallback(() => { setLoadError(''); setSendError(''); }, []);
  const changeDraft = useCallback((value: string) => {
    draftVersion.current++;
    setDraft(value);
  }, []);

  const selectConversation = useCallback((id: number | null) => {
    if (activeTicket.current === id) return;
    activeTicket.current = id;
    selectionVersion.current++;
    setMessages([]);
    setSending(false);
    clearError();
    // Preserve the existing draft on navigation; reset clears it on logout.
  }, [clearError]);

  const reset = useCallback(() => {
    generation.current++;
    selectionVersion.current++;
    draftVersion.current++;
    activeTicket.current = null;
    setMessages([]);
    setDraft('');
    setSending(false);
    clearError();
  }, [clearError]);

  const receiveMessage = useCallback((incoming: Message) => {
    if (incoming.ticketId !== activeTicket.current) return;
    setMessages((current) => mergeMessages(current, [incoming], incoming.ticketId));
  }, []);

  const refresh = useCallback(async (token: string, id: number, recovery?: AbortSignal) => {
    if (activeTicket.current !== id) return;
    const version = generation.current;
    const selection = selectionVersion.current;
    const isCurrent = () => generation.current === version && selectionVersion.current === selection && activeTicket.current === id;
    if (!recovery) setLoadError('');
    try {
      const items = await listMessages(token, id, recovery);
      if (!isCurrent()) return;
      setLoadError('');
      setMessages((current) => mergeMessages(items, current, id));
    } catch (error) {
      if (!isCurrent()) return;
      if (recovery) throw error;
      setLoadError(displayError(error));
    }
  }, []);

  const send = useCallback(async (token: string) => {
    const id = activeTicket.current;
    const content = draft.trim();
    if (id === null || !content) return;
    const version = generation.current;
    const selection = selectionVersion.current;
    const submittedDraft = draftVersion.current;
    const isCurrent = () => generation.current === version && selectionVersion.current === selection && activeTicket.current === id;
    setSending(true);
    setSendError('');
    try {
      const created = await sendMessage(token, id, content);
      if (!isCurrent()) return;
      setMessages((current) => mergeMessages(current, [created], id));
      // Typing while the request is pending must not lose the next message.
      if (draftVersion.current === submittedDraft) changeDraft('');
    } catch (error) {
      if (isCurrent()) setSendError(displayError(error));
    } finally {
      if (isCurrent()) setSending(false);
    }
  }, [draft, changeDraft]);

  return {
    messages, draft, sending, error: sendError || loadError,
    selectConversation, changeDraft, clearError, refresh, receiveMessage, send, reset,
  };
}
