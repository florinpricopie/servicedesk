import type { TicketStatus } from '../../shared/contracts/ticketStatus.js';
import type { NewTicketDto, TicketDto } from './api/contracts/ticketDto.js';

export type Ticket = TicketDto;
export type NewTicket = NewTicketDto;
export type Priority = Ticket['priority'];
export type TicketAction = 'assign' | 'resolve' | 'reopen' | 'cancel';
export type PriorityFilter = 'All' | Priority;
export type TicketFilter = 'All' | TicketStatus;
