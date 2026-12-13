import axios from "axios";

export interface Projection {
  completedAt?: string;
  detail: string;
  name: string;
}

export interface Order {
  amount: number;
  completedAt?: string;
  customerName: string;
  durationMilliseconds?: number;
  id: string;
  projections: Projection[];
  registeredAt?: string;
  status: "Saving" | "Processing" | "Completed";
}

export interface OrderRegistration {
  id: string;
  traceId: string;
}

export interface RegisterOrder {
  amount: number;
  customerName: string;
}

const api = axios.create({
  baseURL: import.meta.env.VITE_ORDERS_API_URL,
});

export const registerOrder = async (model: RegisterOrder): Promise<OrderRegistration> =>
  (await api.post<OrderRegistration>("v1/orders", model)).data;

export const getOrder = async (id: string): Promise<Order> =>
  (await api.get<Order>(`v1/orders/${id}`)).data;

/**
 * Builds a Grafana Explore URL that opens the given trace in the Tempo data source of the LGTM stack.
 */
export const traceUrl = (traceId: string): string => {
  const panes = {
    a: {
      datasource: "tempo",
      queries: [
        {
          refId: "A",
          datasource: { type: "tempo", uid: "tempo" },
          queryType: "traceql",
          query: traceId,
        },
      ],
      range: { from: "now-1h", to: "now" },
    },
  };

  return `${import.meta.env.VITE_GRAFANA_URL}/explore?schemaVersion=1&orgId=1&panes=${encodeURIComponent(JSON.stringify(panes))}`;
};
