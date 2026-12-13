<template>
  <v-app>
    <v-main>
      <div class="mx-auto flex max-w-4xl flex-col gap-6 p-6">
        <div class="flex flex-col gap-1">
          <div class="text-2xl font-semibold">Shuttle.Recall OpenTelemetry sample</div>
          <div class="text-sm opacity-70">
            Each order is saved as an event stream by the web-api, after which the summary, risk and fulfilment
            projections, each in its own server, process its events. The whole flow is a single distributed trace.
          </div>
        </div>

        <v-form class="flex flex-col gap-4 sm:flex-row sm:items-start" @submit.prevent="submit">
          <v-text-field
            v-model="customerName"
            label="Customer name"
            density="comfortable"
            hide-details="auto"
            class="flex-1"
          />
          <v-text-field
            v-model.number="amount"
            label="Amount"
            type="number"
            min="0.01"
            step="0.01"
            density="comfortable"
            hide-details="auto"
            class="sm:max-w-40"
          />
          <v-btn
            type="submit"
            color="primary"
            size="large"
            :loading="submitting"
            :disabled="!canSubmit"
            :prepend-icon="mdiSend"
          >
            Submit order
          </v-btn>
        </v-form>

        <v-alert v-if="error" type="error" variant="tonal" closable @click:close="error = ''">
          {{ error }}
        </v-alert>

        <div v-if="orders.length === 0" class="py-8 text-center opacity-60">
          No orders have been submitted yet.
        </div>

        <div v-else class="flex flex-col gap-3">
          <v-card v-for="entry in orders" :key="entry.order.id" variant="tonal">
            <div class="flex flex-col gap-3 p-4">
              <div class="flex flex-col gap-3 sm:flex-row sm:items-center">
                <div class="flex items-center gap-3 sm:w-40">
                  <v-progress-circular
                    v-if="entry.order.status !== 'Completed'"
                    indeterminate
                    size="24"
                    width="3"
                    color="primary"
                  />
                  <v-icon v-else :icon="mdiCheckCircle" color="success" />
                  <v-chip :color="entry.order.status === 'Completed' ? 'success' : 'primary'" size="small" label>
                    {{ entry.order.status }}
                  </v-chip>
                </div>

                <div class="flex min-w-0 flex-1 flex-col">
                  <div class="font-medium">{{ entry.order.customerName }} &middot; {{ entry.order.amount.toFixed(2) }}</div>
                  <div class="truncate font-mono text-xs opacity-60">order {{ entry.order.id }}</div>
                  <div class="truncate font-mono text-xs opacity-60">trace {{ entry.traceId }}</div>
                </div>

                <div class="flex flex-col items-start gap-1 sm:items-end">
                  <div v-if="entry.order.status === 'Completed'" class="text-sm">
                    projected in {{ Math.round(entry.order.durationMilliseconds ?? 0) }} ms
                  </div>
                  <v-btn
                    :href="traceUrl(entry.traceId)"
                    target="_blank"
                    variant="text"
                    size="small"
                    color="secondary"
                    :append-icon="mdiOpenInNew"
                  >
                    View trace
                  </v-btn>
                </div>
              </div>

              <div class="grid grid-cols-1 gap-2 sm:grid-cols-3">
                <div
                  v-for="projection in entry.order.projections"
                  :key="projection.name"
                  class="flex items-start gap-2 rounded border border-white/10 p-2"
                >
                  <v-icon
                    :icon="projection.completedAt ? mdiCheckCircle : mdiProgressClock"
                    :color="projection.completedAt ? 'success' : 'primary'"
                    size="small"
                  />
                  <div class="flex min-w-0 flex-col">
                    <div class="font-mono text-xs">{{ projection.name }}</div>
                    <div class="truncate text-xs opacity-70">{{ projection.detail || "processing..." }}</div>
                  </div>
                </div>
              </div>
            </div>
          </v-card>
        </div>
      </div>
    </v-main>
  </v-app>
</template>

<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref } from "vue";
import { mdiCheckCircle, mdiOpenInNew, mdiProgressClock, mdiSend } from "@mdi/js";
import { getOrder, registerOrder, traceUrl, type Order } from "@/api";

interface Entry {
  order: Order;
  traceId: string;
}

const projectionNames = ["order-summary", "order-risk", "order-fulfilment"];

const customerName = ref("Ada Lovelace");
const amount = ref<number>(125);
const submitting = ref(false);
const error = ref("");
const orders = ref<Entry[]>([]);

const canSubmit = computed(() => customerName.value.trim().length > 0 && amount.value > 0);

const submit = async () => {
  if (!canSubmit.value) {
    return;
  }

  submitting.value = true;
  error.value = "";

  try {
    const model = { customerName: customerName.value.trim(), amount: amount.value };
    const registration = await registerOrder(model);

    orders.value.unshift({
      traceId: registration.traceId,
      order: {
        ...model,
        id: registration.id,
        status: "Saving",
        projections: projectionNames.map((name) => ({ name, detail: "" })),
      },
    });
  } catch (e) {
    error.value = `The order could not be submitted; is the web-api running? (${e instanceof Error ? e.message : e})`;
  } finally {
    submitting.value = false;
  }
};

// Polls the web-api for every order that has not yet been processed by all of the projections.
const poll = async () => {
  const pending = orders.value.filter((entry) => entry.order.status !== "Completed");

  await Promise.all(
    pending.map(async (entry) => {
      try {
        entry.order = await getOrder(entry.order.id);
      } catch {
        // the next poll will try again
      }
    }),
  );
};

let timer: ReturnType<typeof setInterval> | undefined;

onMounted(() => {
  timer = setInterval(poll, 1000);
});

onUnmounted(() => {
  clearInterval(timer);
});
</script>
