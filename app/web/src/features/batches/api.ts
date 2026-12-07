import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { apiFetch } from '@/lib/apiFetch';

export type BatchStatus =
  'plan' | 'prep' | 'brew_day' | 'ferment' | 'condition' | 'package' | 'done';

export type BatchSummary = {
  id: number;
  number: number;
  name: string;
  styleCode: string;
  styleName: string | null;
  brewDate: string;
  status: BatchStatus;
};

export type BrewableRecipe = {
  id: number;
  styleCode: string;
  styleName: string | null;
  og: number | null;
  fg: number | null;
  abv: number | null;
  ibu: number | null;
  batchL: number;
  createdAt: string;
};

export type CreateBatchRequest = {
  recipeId: number;
  name: string;
  brewDate: string;
};

export type CreatedBatch = {
  id: number;
  number: number;
  name: string;
};

export type ProblemDetails = {
  title?: string;
  detail?: string;
  status?: number;
  errors?: Record<string, string[]>;
};

export class ApiProblemError extends Error {
  problem: ProblemDetails;

  constructor(problem: ProblemDetails) {
    super(problem.detail ?? problem.title ?? 'There is some problem.');

    this.problem = problem;
  }
}

export type PlannedValue = {
  key: string;
  label: string;
  unit: string;
  value: number;
};

export type BatchStep = {
  id: number;
  position: number;
  title: string;
  planned: PlannedValue[];
  actual: Record<string, number>;
  note: string | null;
  doneAt: string | null;
};

export type BatchItem = {
  id: number;
  sourceItemId: number | null;
  ingredientId: number | null;
  rawName: string;
  usage: string;
  timeMin: number | null;
  percentage: number | null;
  amount: number;
  unit: string;
};

export type BatchItemGroups = {
  fermentables: BatchItem[];
  hops: BatchItem[];
  yeast: BatchItem[];
  extras: BatchItem[];
};

export type BatchDetail = {
  id: number;
  number: number;
  name: string;
  styleCode: string;
  styleName: string | null;
  brewDate: string;
  status: BatchStatus;
  og: number | null;
  measuredOG: number | null;
  fg: number | null;
  abv: number | null;
  ibu: number | null;
  srm: number | null;
  items: BatchItemGroups;
  steps: BatchStep[];
};

export type TickStepRequest = {
  stepId: number;
  done: boolean;
};

export type SaveStepRequest = {
  stepId: number;
  actual: Record<string, number>;
  note: string;
};

async function readJson<T>(response: Response, failure: string): Promise<T> {
  if (!response.ok) {
    throw new Error(`${failure}: ${response.status}`);
  }

  return response.json();
}

async function fetchBatches(): Promise<BatchSummary[]> {
  const response = await apiFetch('/api/batches');

  return readJson(response, 'Loading the batches failed');
}

async function fetchBrewableRecipes(): Promise<BrewableRecipe[]> {
  const response = await apiFetch('/api/recipes/brewable');

  return readJson(response, 'Loading the recipes failed');
}

async function createBatch(request: CreateBatchRequest): Promise<CreatedBatch> {
  const response = await apiFetch('/api/batches', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(request),
  });

  if (response.headers.get('Content-Type') === 'application/problem+json') {
    throw new ApiProblemError(await response.json());
  }

  return readJson(response, 'Creating the batch failed');
}

async function fetchBatch(id: number): Promise<BatchDetail | null> {
  const response = await apiFetch(`/api/batches/${id}`);

  if (response.status === 404) {
    return null;
  }

  return readJson(response, 'Loading the batch failed');
}

async function tickStep(
  batchId: number,
  request: TickStepRequest,
): Promise<BatchStep> {
  const response = await apiFetch(
    `/api/batches/${batchId}/steps/${request.stepId}`,
    {
      method: 'PATCH',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ done: request.done }),
    },
  );

  return readJson(response, 'Saving the step failed');
}

async function saveStep(
  batchId: number,
  request: SaveStepRequest,
): Promise<BatchStep> {
  const response = await apiFetch(
    `/api/batches/${batchId}/steps/${request.stepId}`,
    {
      method: 'PATCH',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ actual: request.actual, note: request.note }),
    },
  );

  return readJson(response, 'Saving the step failed');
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
