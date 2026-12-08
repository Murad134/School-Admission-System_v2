import axios from 'axios';
import type { ApiErrorResponse } from '../types/api';

export function extractApiErrorMessage(error: unknown): string {
  if (axios.isAxiosError<ApiErrorResponse>(error)) {
    if (!error.response) {
      return 'Server unavailable. Please check the backend connection and try again.';
    }

    const body = error.response.data;
    if (body?.error?.message) {
      return body.error.message;
    }

    if (error.response.status >= 500) {
      return 'Server error occurred. Please try again.';
    }

    return `Request failed with status ${error.response.status}.`;
  }

  if (error instanceof Error && error.message) {
    return error.message;
  }

  return 'An unexpected error occurred.';
}
