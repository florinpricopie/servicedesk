export class HttpError extends Error {
  constructor(public readonly status: number, message: string) {
    super(message);
  }
}

export async function responseError(response: Response): Promise<HttpError> {
  let detail = `Request failed (${response.status}).`;
  try {
    const error = await response.json();
    detail = error.detail || error.title || error.message || detail;
  } catch { /* Empty error responses are valid HTTP. */ }
  return new HttpError(response.status, detail);
}
