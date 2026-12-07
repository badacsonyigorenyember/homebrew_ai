import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import type { components } from '@/lib/apiSchema';
import { apiClient, dataOrThrow } from '@/lib/apiClient';

type Schemas = components['schemas'];

export type BatchSummary = Schemas['BatchSummaryResponse'];
export type BrewableRecipe = Schemas['BrewableRecipeResponse'];
export type CreateBatchRequest = Schemas['CreateBatchRequest'];
export type CreatedBatch = Schemas['BatchResponse'];
export type ProblemDetails = Schemas['HttpValidationProblemDetails'];
export type PlannedValue = Schemas['PlannedValue'];
export type BatchStep = Schemas['BatchStepResponse'];
export type BatchItem = Schemas['BatchItemResponse'];
export type BatchItemGroups = Schemas['BatchItemGroups'];
export type BatchDetail = Schemas['BatchDetailResponse'];

export class ApiProblemError extends Error {
  problem: ProblemDetails;

  constructor(problem: ProblemDetails) {
    super(problem.detail ?? problem.title ?? 'There is some problem.');

    this.problem = problem;
  }
}

export type TickStepRequest = {
  stepId: number;
  done: boolean;
};

export type SaveStepRequest = {
  stepId: number;
  actual: Record<string, number>;
  note: string;
};

async function fetchBatches(): Promise<BatchSummary[]> {
  return dataOrThrow(
    await apiClient.GET('/api/batches'),
    'Loading the batches failed',
  );
}

async function fetchBrewableRecipes(): Promise<BrewableRecipe[]> {
  return dataOrThrow(
    await apiClient.GET('/api/recipes/brewable'),
    'Loading the recipes failed',
  );
}

async function createBatch(request: CreateBatchRequest): Promise<CreatedBatch> {
  const result = await apiClient.POST('/api/batches', { body: request });

  if (
    result.error !== undefined &&
    result.response.headers.get('Content-Type') === 'application/problem+json'
  ) {
    throw new ApiProblemError(result.error);
  }

  return dataOrThrow(result, 'Creating the batch failed');
}

async function fetchBatch(id: number): Promise<BatchDetail | null> {
  const result = await apiClient.GET('/api/batches/{id}', {
    params: { path: { id } },
  });

  if (result.response.status === 404) {
    return null;
  }

  return dataOrThrow(result, 'Loading the batch failed');
}

async function tickStep(
  batchId: number,
  request: TickStepRequest,
): Promise<BatchStep> {
  return dataOrThrow(
    await apiClient.PATCH('/api/batches/{id}/steps/{stepId}', {
      params: { path: { id: batchId, stepId: request.stepId } },
      body: { done: request.done },
    }),
    'Saving the step failed',
  );
}

async function saveStep(
  batchId: number,
  request: SaveStepRequest,
): Promise<BatchStep> {
  return dataOrThrow(
    await apiClient.PATCH('/api/batches/{id}/steps/{stepId}', {
      params: { path: { id: batchId, stepId: request.stepId } },
      body: { actual: request.actual, note: request.note },
    }),
    'Saving the step failed',
  );
}

export function useBatches() {
  return useQuery({
    queryKey: ['batches'],
    queryFn: fetchBatches,
  });
}

export function useBrewableRecipes() {
  return useQuery({
    queryKey: ['recipes', 'brewable'],
    queryFn: fetchBrewableRecipes,
  });
}

export function useCreateBatch() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: createBatch,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['batches'] }),
  });
}

export function useBatch(id: number) {
  return useQuery({
    queryKey: ['batches', id],
    queryFn: () => fetchBatch(id),
  });
}

export function useTickStep(batchId: number) {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (request: TickStepRequest) => tickStep(batchId, request),
    onSuccess: () =>
      queryClient.invalidateQueries({ queryKey: ['batches', batchId] }),
  });
}

export function useSaveStep(batchId: number) {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (request: SaveStepRequest) => saveStep(batchId, request),
    onSuccess: () =>
      queryClient.invalidateQueries({ queryKey: ['batches', batchId] }),
  });
}
