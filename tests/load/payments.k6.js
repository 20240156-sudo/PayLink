// Load test for NFR "Performance": 100 payments/second sustained for 1 minute against the mock billers.
// Run (stack must be up):  docker run --rm -i --network host \
//   -e BASE_URL=http://localhost:5087 -e SERVICE_ID=<guid> -e CUSTOMER_IDS=<guid,guid,...> grafana/k6 run - < tests/load/payments.k6.js
// Prerequisites: customers have enough balance, and the fraud limits are relaxed in the test environment
// (daily limit and the 5-payments-per-60s velocity rule would otherwise reject most requests - that is
// correct behaviour, not a performance problem). Record the printed numbers in docs/performance-test.md.
import http from 'k6/http';
import { check } from 'k6';
import { uuidv4 } from 'https://jslib.k6.io/k6-utils/1.4.0/index.js';

const BASE = __ENV.BASE_URL || 'http://localhost:5087';
const SERVICE_ID = __ENV.SERVICE_ID;
const CUSTOMERS = (__ENV.CUSTOMER_IDS || '').split(',').filter(Boolean);

export const options = {
  scenarios: {
    sustained: { executor: 'constant-arrival-rate', rate: 100, timeUnit: '1s',
                 duration: '1m', preAllocatedVUs: 200, maxVUs: 500 },
  },
  thresholds: {
    http_req_failed: ['rate<0.01'],
    http_req_duration: ['p(95)<1500'],
  },
};

export default function () {
  const customerId = CUSTOMERS[Math.floor(Math.random() * CUSTOMERS.length)];
  const body = JSON.stringify({ customerId, serviceId: SERVICE_ID, amount: 10, currency: 'EGP',
                                billerParameters: { meterNumber: '123456789' } });
  const res = http.post(`${BASE}/api/payments`, body,
    { headers: { 'Content-Type': 'application/json', 'Idempotency-Key': uuidv4() } });
  check(res, { 'accepted (2xx)': (r) => r.status >= 200 && r.status < 300 });
}
