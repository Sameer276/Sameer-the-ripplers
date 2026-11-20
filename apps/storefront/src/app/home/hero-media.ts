export interface CampaignSource {
 readonly src: string | null;
 readonly poster: string;
 readonly srcset: string;
 readonly width: number;
 readonly height: number;
}

// The latest requested design uses the same portrait campaign as a single full-width
// desktop video. CSS crops it to the wide frame; no blur or composited foreground is encoded.
export const CAMPAIGN_MEDIA: Readonly<{desktop: CampaignSource; mobile: CampaignSource}> = {
 desktop: {
  src: '/media/ripplers-campaign-desktop-portrait-v3.mp4',
  poster: '/media/ripplers-poster-desktop-1080-v3.webp',
  srcset: '/media/ripplers-poster-mobile-720-v1.webp 720w, /media/ripplers-poster-desktop-1080-v3.webp 1080w',
  width: 1080, height: 1920
 },
 mobile: {
  src: '/media/ripplers-campaign-mobile-v1.mp4',
  poster: '/media/ripplers-poster-mobile-720-v1.webp',
  srcset: '/media/ripplers-poster-mobile-480-v1.webp 480w, /media/ripplers-poster-mobile-720-v1.webp 720w',
  width: 720, height: 1280
 }
};
