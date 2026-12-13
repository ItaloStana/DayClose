import { redirect } from "next/navigation";

type Props = { params: Promise<{ date: string }> };

export default async function LegacyDayPage({ params }: Props) {
  const { date } = await params;
  redirect(`/w/1/day/${date}`);
}