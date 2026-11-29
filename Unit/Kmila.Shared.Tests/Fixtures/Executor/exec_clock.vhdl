-- A plain loop with a wait runs as long as the simulation: more than 100 000 iterations.
entity exec_clock is
  port (n : out integer);
end entity;

architecture sim of exec_clock is
begin
  process
    variable k : integer := 0;
  begin
    loop
      k := k + 1;
      n <= k;
      wait for 1 ps;
    end loop;
  end process;
end architecture;
