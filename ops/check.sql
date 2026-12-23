-- Checks that the books of a shop add up. It only reads. Any difference is an error.
DO $$
DECLARE
    problem text;
BEGIN
    SELECT string_agg(name || ': ' || wrong, ', ') INTO problem FROM (
        SELECT 'stock levels that differ from the ledger' AS name, count(*) AS wrong FROM (
            SELECT variant_id, location_id, sum(quantity) AS quantity FROM stock_movements GROUP BY variant_id, location_id) m
            FULL JOIN stock_levels l USING (variant_id, location_id) WHERE coalesce(m.quantity, 0) <> coalesce(l.on_hand, 0)
        UNION ALL
        SELECT 'reserved goods that no order holds', count(*) FROM (
            SELECT variant_id, location_id, sum(quantity) AS quantity FROM stock_reservations WHERE closed_at IS NULL GROUP BY variant_id, location_id) r
            FULL JOIN stock_levels l USING (variant_id, location_id) WHERE coalesce(r.quantity, 0) <> coalesce(l.reserved, 0)
        UNION ALL
        SELECT 'serial numbers that differ from the stock level', count(*) FROM (
            SELECT variant_id, location_id, count(*) FILTER (WHERE status IN ('InStock', 'Reserved')) AS pieces FROM stock_units GROUP BY variant_id, location_id) u
            JOIN stock_levels l USING (variant_id, location_id) WHERE u.pieces <> l.on_hand
        UNION ALL
        SELECT 'orders whose lines do not add up', count(*) FROM orders o
            WHERE o.total <> o.delivery_fee + (SELECT coalesce(sum(line_total), 0) FROM order_lines WHERE order_id = o.id)
        UNION ALL
        SELECT 'orders with more refunds than payments', count(*) FROM orders o
            WHERE (SELECT coalesce(sum(amount), 0) FROM refunds WHERE order_id = o.id)
                > (SELECT coalesce(sum(amount), 0) FROM payments WHERE order_id = o.id)
        UNION ALL
        SELECT 'order lines with more returned than sold', count(*) FROM order_lines l
            WHERE l.quantity < (SELECT coalesce(sum(quantity), 0) FROM return_lines WHERE order_line_id = l.id)
        UNION ALL
        SELECT 'missing locks on finished records', 11 - count(*) FROM pg_trigger
            WHERE tgname = 'append_only' AND tgenabled = 'O' AND tgrelid::regclass::text IN (
                'stock_movements', 'payments', 'refunds', 'order_lines', 'returns', 'return_lines', 'audit_entries', 'configuration_versions',
                'delivery_settlements', 'delivery_settlement_payments', 'media_contents')
    ) checks WHERE wrong <> 0;
    IF problem IS NOT NULL THEN
        RAISE EXCEPTION 'The books are not correct: %', problem;
    END IF;
END $$;
