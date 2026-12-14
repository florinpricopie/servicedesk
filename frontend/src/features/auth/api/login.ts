import { request } from '../../../shared/api/http';
import { LoginResponseDtoSchema } from './contracts/userDto';

export function login(email: string, password: string) {
  return request('/api/auth/login', LoginResponseDtoSchema, {
    method: 'POST', body: { email, password },
  });
}
