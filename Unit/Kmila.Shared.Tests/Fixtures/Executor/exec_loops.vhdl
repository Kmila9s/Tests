-- exit/next with a label, taken after the process resumed from a wait inside the inner loop.
entity exec_loops is
  port (cnt : out integer; last : out integer);
end entity;

architecture sim of exec_loops is
begin
  process
    variable c : integer := 0;
  begin
    outer : for i in 1 to 4 loop
      inner : for j in 1 to 4 loop
        wait for 1 ns;
        next outer when j = i;
        exit outer when i = 4;
        c := c + 10 * i + j;
        cnt <= c;
      end loop inner;
    end loop outer;
    last <= c;
    wait;
  end process;
end architecture;
