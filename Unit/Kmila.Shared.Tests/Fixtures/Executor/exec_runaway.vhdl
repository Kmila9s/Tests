-- A loop that never suspends: GHDL runs it for ever; Kmila stops it with an error.
entity exec_runaway is
  port (y : out integer);
end entity;

architecture sim of exec_runaway is
begin
  process
    variable k : integer := 0;
  begin
    while true loop
      k := k + 1;
    end loop;
    y <= k;
    wait;
  end process;
end architecture;
