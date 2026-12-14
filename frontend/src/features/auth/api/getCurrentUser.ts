import { request } from '../../../shared/api/http';
import { UserDtoSchema } from './contracts/userDto';

export function getCurrentUser(token: string) {
  return request('/api/auth/me', UserDtoSchema, { token });
}
