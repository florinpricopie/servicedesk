export type Role = 'Client' | 'Agent';

export type User = {
  id: number;
  name: string;
  email: string;
  role: Role;
  credits: number;
};
