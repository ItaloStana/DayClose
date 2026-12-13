import { redirect } from "next/navigation";

type Props = { params: Promise<{ ym: string }> };

export default async function LegacyMonthPage({ params }: Props) {
  const { ym } = await params;
  redirect(`/w/1/month/${ym}`);
}