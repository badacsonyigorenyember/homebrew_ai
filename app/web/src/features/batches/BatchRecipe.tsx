import type { BatchItem, BatchItemGroups } from '@/features/batches/api';

type ItemGroupProps = {
  title: string;
  items: BatchItem[];
};

type BatchRecipeProps = {
  items: BatchItemGroups;
};

function itemDetail(item: BatchItem): string {
  const formattedUsage = item.usage.replace('_', ' ');

  if (item.timeMin !== null && item.timeMin > 0) {
    return `${formattedUsage} ${item.timeMin} min`;
  }

  return formattedUsage;
}

function ItemGroup({ title, items }: ItemGroupProps) {
  if (items.length === 0) {
    return null;
  }

  return (
    <div className={'flex flex-col gap-1'}>
      <h3 className={'font-medium'}>{title}</h3>
      <ul className={'flex flex-col gap-1 text-sm'}>
        {items.map((item) => (
          <li key={item.id} className={'flex justify-between gap-2'}>
            <span className={'min-w-0 wrap-break-word'}>
              {item.rawName}{' '}
              <span className={'text-muted-foreground'}>
                {itemDetail(item)}
              </span>
            </span>
            <span className={'shrink-0 tabular-nums'}>
              {item.amount} {item.unit}
            </span>
          </li>
        ))}
      </ul>
    </div>
  );
}

export function BatchRecipe({ items }: BatchRecipeProps) {
  return (
    <section className={'flex min-w-0 flex-col gap-3'}>
      <h2 className={'text-lg font-semibold'}>Recipe</h2>
      <ItemGroup title={'Fermentables'} items={items.fermentables} />
      <ItemGroup title={'Hops'} items={items.hops} />
      <ItemGroup title={'Yeast'} items={items.yeast} />
      <ItemGroup title={'Extras'} items={items.extras} />
    </section>
  );
}
