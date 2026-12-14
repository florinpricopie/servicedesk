import { z } from 'zod';

export const UserSummaryDtoSchema = z.object({
  id: z.int(),
  name: z.string(),
});
