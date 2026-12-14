import { z } from 'zod';

const ErrorDtoSchema = z.object({
  detail: z.string().nullish(),
  title: z.string().nullish(),
  message: z.string().nullish(),
});

export class HttpError extends Error {
  constructor(public readonly status: number, message: string) {
    super(message);
  }
}

export async function responseError(response: Response): Promise<HttpError> {
  let detail = `Request failed (${response.status}).`;
  try {
    const error = ErrorDtoSchema.parse(await response.json());
    detail = error.detail || error.title || error.message || detail;
  } catch { /* Empty error responses are valid HTTP. */ }
  return new HttpError(response.status, detail);
}
