import { Children, type CSSProperties, type ReactNode } from "react";
import { useLocation } from "react-router-dom";

function staggerStyle(index: number): CSSProperties {
  return { "--motion-index": index } as CSSProperties;
}

export function PageTransition({ children }: { children: ReactNode }) {
  const location = useLocation();
  return (
    <div className="motion-page-enter" key={location.pathname}>
      {children}
    </div>
  );
}

export function StaggeredCards({ children, className = "" }: { children: ReactNode; className?: string }) {
  return (
    <div className={`motion-stagger ${className}`.trim()}>
      {Children.map(children, (child, index) => (
        <div className="motion-stagger-item" style={staggerStyle(index)}>
          {child}
        </div>
      ))}
    </div>
  );
}

export function StaggeredList<T>({
  items,
  renderItem,
  className = "",
}: {
  items: T[];
  renderItem: (item: T, index: number) => ReactNode;
  className?: string;
}) {
  return (
    <div className={`motion-stagger ${className}`.trim()}>
      {items.map((item, index) => (
        <div className="motion-stagger-item" style={staggerStyle(index)} key={index}>
          {renderItem(item, index)}
        </div>
      ))}
    </div>
  );
}
