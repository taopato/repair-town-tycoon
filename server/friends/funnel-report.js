'use strict';

const { load, funnelSummary } = require('./server');

load();
process.stdout.write(JSON.stringify(funnelSummary(), null, 2) + '\n');
