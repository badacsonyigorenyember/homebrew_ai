import type { BatchDetail } from '@/features/batches/api';

type BatchNumberProps = {
  batch: BatchDetail;
};

type KeyNumberProps = {
  label: string;
  value: string;
};
function numberText(value: number | null, digits: number): string {
  return value === null ? '-' : value.toFixed(digits);
}

function KeyNumber({ label, value }: KeyNumberProps) {
  return (
    <div>
      <dt className={'text-xs text-muted-foreground'}>{label}</dt>
      <dd className={'text-lg font-semibold tabular-nums'}>{value}</dd>
    </div>
  );
}

export function BatchNumbers({ batch }: BatchNumberProps) {
  return (
    <dl className={'grid grid-cols-3 gap-3 sm:grid-cols-6'}>
      <KeyNumber label={'OG'} value={numberText(batch.og, 3)} />
      <KeyNumber
        label={'Measured OG'}
        value={numberText(batch.measuredOG, 3)}
      />
      <KeyNumber label={'FG'} value={numberText(batch.fg, 3)} />
      <KeyNumber label={'ABV'} value={numberText(batch.abv, 1)} />
      <KeyNumber label={'IBU'} value={numberText(batch.ibu, 0)} />
      <KeyNumber label={'SRM'} value={numberText(batch.srm, 1)} />
    </dl>
  );
}
