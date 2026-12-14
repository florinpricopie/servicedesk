import { z } from 'zod';
import { UserSummaryDtoSchema } from '../../../../shared/contracts/userSummary.js';

export const UserDtoSchema = UserSummaryDtoSchema.extend({
  email: z.string(),
  role: z.enum(['Client', 'Agent']),
  credits: z.int(),
});

export const LoginResponseDtoSchema = z.object({
  token: z.string().min(1),
  user: UserDtoSchema,
});

export type UserDto = z.infer<typeof UserDtoSchema>;
