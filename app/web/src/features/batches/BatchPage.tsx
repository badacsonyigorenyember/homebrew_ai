import { useParams } from 'react-router';
import { useBatch } from '@/features/batches/api.ts';
import { BatchNumbers } from '@/features/batches/BatchNumbers';
import { BrewDayChecklist } from '@/features/batches/BrewDayChecklist';
import { BatchRecipe } from '@/features/batches/BatchRecipe';

export function BatchPage() {
  const { id } = useParams();
  const batch = useBatch(Number(id));

  if (batch.isPending) {
    return <p>Loading...</p>;
  }

  if (batch.isError) {
    return <p>Something went wrong: {batch.error.message}</p>;
  }

  if (batch.data === null) {
    return <h1 className={'text-2xl font-semibold'}>Batch not found</h1>;
  }

  return (
    <div className={'flex flex-col gap-6'}>
      <div>
        <h1 className={'text-2xl font-semibold'}>{batch.data.name}</h1>
        <p className={'text-sm text-muted-foreground'}>
          {'#'}
          {batch.data.number}
          {' · '}
          {batch.data.styleName ?? batch.data.styleCode}
          {' · '}
          {batch.data.brewDate}
        </p>
      </div>
      <BatchNumbers batch={batch.data} />
      <div className="grid gap-6 lg:grid-cols-3">
        <BrewDayChecklist batchId={batch.data.id} steps={batch.data.steps} />
        <BatchRecipe items={batch.data.items} />
      </div>
    </div>
  );
}
