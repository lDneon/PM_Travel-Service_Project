import test from 'node:test';
import assert from 'node:assert/strict';
import { holidayErrorMessage } from '../../Auzigo_Project/wwwroot/js/home.js';

test('unavailable and unsupported holiday searches explain the dependency', () => {
    assert.match(holidayErrorMessage({ status: 503 }), /currently unavailable/);
    assert.match(holidayErrorMessage({ status: 501 }), /Roundtrip.*not available/);
});
test('validation errors retain actionable field messages', () => {
    assert.equal(holidayErrorMessage({ status: 400, errors: { AdultCount: ['Choose 1–4 adults.'], DepartureDate: ['Date required.'] } }),
        'Check your search details. Choose 1–4 adults. Date required.');
});
test('unexpected and network failures do not reveal exception details', () => {
    for (const error of [{ status: 500, message: 'secret SQL' }, new Error('private network info')]) {
        assert.equal(holidayErrorMessage(error), 'We could not retrieve holiday recommendations. Please try again.');
    }
});
