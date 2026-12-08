import { useQuery } from '@tanstack/react-query';
import { fetchHealthStatus } from '../services/healthService';

export function useHealth() {
  return useQuery({
    queryKey: ['health'],
    queryFn: fetchHealthStatus,
    retry: false,
    refetchOnWindowFocus: false,
  });
}
