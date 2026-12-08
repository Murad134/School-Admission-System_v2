export interface ApiErrorBody {
  code: string;
  message: string;
  details?: unknown;
}

export interface ApiErrorResponse {
  error: ApiErrorBody;
}

export interface HealthDependencyStatus {
  status: string;
  detail?: string | null;
}

export interface HealthResponse {
  status: string;
  service: string;
  timestampUtc: string;
  postgres: HealthDependencyStatus;
  redis: HealthDependencyStatus;
}
