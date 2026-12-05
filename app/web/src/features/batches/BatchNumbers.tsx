import type { BatchDetail } from '@/features/batches/api';

type BatchNumberProps = {
  batch: BatchDetail;
};

function numberText(value: number | null, digits: number): string {
  return value === null ? '-' : value.toFixed(digits);
}

export function BatchNumbers({ batch }: BatchNumberProps) {
  return (
    <dl className={'grid grid-cols-3 gap-3 sm:grid-cols-5'}>
      <div>
        <dt className="text-xs text-muted-foreground">OG</dt>
        <dd className={'text-lg font-semibold tabular-nums'}>
          {numberText(batch.og, 3)}
        </dd>
      </div>
      <div>
        <dt className="text-xs text-muted-foreground">FG</dt>
        <dd className={'text-lg font-semibold tabular-nums'}>
          {numberText(batch.fg, 3)}
        </dd>
      </div>
      <div>
        <dt className="text-xs text-muted-foreground">ABV %</dt>
        <dd className={'text-lg font-semibold tabular-nums'}>
          {numberText(batch.abv, 1)}
        </dd>
      </div>
      <div>
        <dt className="text-xs text-muted-foreground">IBU</dt>
        <dd className={'text-lg font-semibold tabular-nums'}>
          {numberText(batch.ibu, 0)}
        </dd>
      </div>
      <div>
        <dt className="text-xs text-muted-foreground">SRM</dt>
        <dd className={'text-lg font-semibold tabular-nums'}>
          {numberText(batch.srm, 1)}
        </dd>
      </div>
    </dl>
  );
}
