import { TicketStatus } from '../../shared/contracts/ticketStatus';
import styles from './ConversationPanel.module.css';
import ui from '../../shared/ui/ui.module.css';
import { useEffect, useRef, type FormEvent } from 'react';
import { MessageSquare, Send } from 'lucide-react';
import type { Message } from './types';
import type { Ticket } from '../tickets/types';
import type { User } from '../auth/types';
import { dateTime, initials } from '../../shared/utils/format';

type Props = {
  ticket: Ticket;
  user: User;
  canChat: boolean;
  messages: Message[];
  message: string;
  sendDisabled: boolean;
  onMessageChange: (message: string) => void;
  onSend: (event: FormEvent<HTMLFormElement>) => void;
};

export function ConversationPanel({ ticket, user, canChat, messages, message, sendDisabled, onMessageChange, onSend }: Props) {
  const visibleMessages = messages.filter((item) => item.ticketId === ticket.id);
  const messageEnd = useRef<HTMLDivElement>(null);
  useEffect(() => { messageEnd.current?.scrollIntoView({ behavior: 'smooth', block: 'nearest' }); }, [messages]);

  return (
    <section className={`${ui['panel']} ${styles['conversation-panel']}`}>
      <div className={`${ui['panel-header']} ${styles['header']}`}>
        <div><h2>Conversation</h2><p>Keep everything about this request together.</p></div>
        <MessageSquare size={19} />
      </div>
      {canChat ? (
        <>
          <div className={styles['messages']}>
            {visibleMessages.length === 0 && (
              <div className={styles['conversation-empty']}>
                <MessageSquare size={22} /><strong>Start the conversation</strong>
                <p>Messages about this request will appear here.</p>
              </div>
            )}
            {visibleMessages.map((item) => (
              <div className={`${styles['message']} ${item.authorId === user.id ? styles['mine'] : ''}`} key={item.id}>
                <div className={`${ui['avatar']} ${styles['message-avatar']}`}>{initials(item.authorName)}</div>
                <div className={styles['message-content']}>
                  <div className={styles['message-meta']}><strong>{item.authorId === user.id ? 'You' : item.authorName}</strong><span>{dateTime(item.createdAt)}</span></div>
                  <p>{item.content}</p>
                </div>
              </div>
            ))}
            <div ref={messageEnd} />
          </div>
          {ticket.statusId !== TicketStatus.Resolved ? (
            <form className={styles['message-form']} onSubmit={onSend}>
              <input aria-label="Write a message" placeholder="Write a message..." maxLength={2000} value={message} onChange={(e) => onMessageChange(e.target.value)} />
              <button type="submit" className={styles['send-button']} disabled={sendDisabled || !message.trim()} aria-label="Send message"><Send size={18} /></button>
            </form>
          ) : <div className={styles['chat-closed']}>This request is resolved. The conversation is read-only.</div>}
        </>
      ) : (
        <div className={`${styles['conversation-empty']} ${styles['chat-locked']}`}>
          <MessageSquare size={22} /><strong>Conversation opens after assignment</strong>
          <p>Once an agent takes this request, the participants can chat here.</p>
        </div>
      )}
    </section>
  );
}
