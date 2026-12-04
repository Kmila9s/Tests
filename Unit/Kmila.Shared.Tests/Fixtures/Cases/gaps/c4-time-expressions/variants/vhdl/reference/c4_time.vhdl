-- C4/C26 (v3.2.5 E): time expressions by the one evaluator: T / 3 truncates to the fs (GHDL), real x time, n x time.
entity c4_time is end entity;
architecture sim of c4_time is
  signal s : bit := '0';
  constant T : time := 20 ns;
begin
  process begin
    wait for T / 3;       -- 6666666.67 fs
    s <= '1';
    wait for 2.5 ns * 1.1;  -- 2750000.0000000005 fs
    s <= '0';
    wait for 1 ns / 7;    -- 142857.14 fs
    s <= '1';
    wait for T * 2 / 3;
    s <= '1';
    wait for 2.5 * 1 ns;
    s <= '0';
    wait for 3 * 1 ns;
    s <= '0';
    wait;
  end process;
end architecture;
