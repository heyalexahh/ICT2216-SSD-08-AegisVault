export const chartAnimationDurations = {
  fast: 450,
  standard: 700,
  slow: 900,
};

export const rechartsAnimationProps = {
  lineOrArea: {
    isAnimationActive: true,
    animationBegin: 80,
    animationDuration: chartAnimationDurations.standard,
    animationEasing: "ease-out",
  },
  bar: {
    isAnimationActive: true,
    animationBegin: 80,
    animationDuration: chartAnimationDurations.standard,
    animationEasing: "ease-out",
  },
  pieOrDonut: {
    isAnimationActive: true,
    animationBegin: 80,
    animationDuration: chartAnimationDurations.slow,
    animationEasing: "ease-out",
  },
} as const;

export const chartJsAnimationOptions = {
  lineOrArea: {
    animation: {
      duration: chartAnimationDurations.standard,
      easing: "easeOutCubic",
      x: { from: 0 },
    },
  },
  bar: {
    animation: {
      duration: chartAnimationDurations.standard,
      easing: "easeOutCubic",
      y: { from: 0 },
    },
  },
  doughnut: {
    animation: {
      animateRotate: true,
      animateScale: true,
      duration: chartAnimationDurations.slow,
      easing: "easeOutCubic",
    },
  },
} as const;

export const nivoMotionConfig = {
  animate: true,
  motionConfig: "gentle",
  transitionMode: "startAngle",
} as const;
