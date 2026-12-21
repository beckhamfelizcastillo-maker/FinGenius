import type { NextConfig } from "next";

const apiOrigin = process.env.FINGENIUS_API_ORIGIN ?? "http://127.0.0.1:5080";

const nextConfig: NextConfig = {
  poweredByHeader: false,
  async rewrites() {
    return [{ source: "/api/:path*", destination: `${apiOrigin}/api/:path*` }];
  },
};

export default nextConfig;
