import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  env: {
    NEXT_PUBLIC_DAYCLOSE_API_URL:
      process.env.NEXT_PUBLIC_DAYCLOSE_API_URL ?? process.env.DAYCLOSE_API_URL ?? "",
  },
};

export default nextConfig;